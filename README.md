# Service Bus Demo — Command (Queue) vs Event (Topic) e Topic → Subscription → Queue

Projeto didático em **.NET 8** para praticar:

- **Command (Queue)**: um produtor, uma fila, um tipo de consumidor (ex.: billing).
- **Event (Topic)**: um produtor, um topic, várias subscriptions (cada uma pode encaminhar para uma queue).
- **Topic → Subscription → Queue**: a subscription encaminha mensagens para uma queue; o worker consome só da queue (isolamento e escalabilidade).

Não há emulador local para Azure Service Bus (Azurite é só para Storage). O projeto usa **Azure Service Bus real**; a connection string é configurada por variável de ambiente ou appsettings.

---

## 1. Visão geral: Queue vs Topic

| | **Queue** | **Topic** |
|---|-----------|-----------|
| **Modelo** | Fila ponto a ponto (1 produtor → 1 fila → 1 lógica de consumidor) | Pub/Sub (1 produtor → 1 topic → N subscriptions) |
| **Uso típico** | Commands: “faça esta cobrança” | Events: “pedido pago” — vários assinantes (audit, notificação, etc.) |
| **Consumidor** | Um (ou um pool de workers na mesma fila) | Várias subscriptions; cada uma pode ter sua queue (forward) |

- **Command (Queue)**: você envia um comando para uma fila; um worker processa (ex.: `billing-queue` → Worker.Billing).
- **Event (Topic)**: você publica um evento no topic; cada subscription recebe uma cópia; com **Auto-Forward** a subscription pode encaminhar para uma queue; o worker consome só da queue (ex.: `orders-topic` → `audit-subscription` → `audit-queue` → Worker.Audit).

---

## 2. Arquitetura e fluxos (Mermaid)

### Visão geral da arquitetura

```mermaid
flowchart TB
    subgraph Cliente
        HTTP[Cliente HTTP / Postman]
    end

    subgraph API["Api.Publisher"]
        Api[Web API]
    end

    subgraph ServiceBus["Azure Service Bus"]
        BQ[(billing-queue)]
        OT[(orders-topic)]
        SUB[audit-subscription Auto-Forward]
        AQ[(audit-queue)]
    end

    subgraph Workers
        WB[Worker.Billing]
        WA[Worker.Audit]
    end

    HTTP -->|"POST /commands/billing"| Api
    HTTP -->|"POST /events/order-paid"| Api
    Api --> BQ
    Api --> OT
    OT --> SUB
    SUB --> AQ
    BQ --> WB
    AQ --> WA
```

### Fluxo Command (Queue)

```mermaid
sequenceDiagram
    participant C as Cliente
    participant API as Api.Publisher
    participant Q as billing-queue
    participant W as Worker.Billing

    C->>API: POST /commands/billing
    API->>API: 202 Accepted + correlationId
    API->>Q: Send BillingCommand
    Q->>W: ProcessMessage
    W->>W: Idempotência, processa, Complete
```

### Fluxo Event (Topic → Subscription → Queue)

```mermaid
sequenceDiagram
    participant C as Cliente
    participant API as Api.Publisher
    participant T as orders-topic
    participant S as audit-subscription
    participant Q as audit-queue
    participant W as Worker.Audit

    C->>API: POST /events/order-paid
    API->>API: 202 Accepted + correlationId
    API->>T: Publish OrderPaidEvent
    T->>S: Entrega cópia
    S->>Q: Auto-Forward
    Q->>W: ProcessMessage
    W->>W: Audit, Complete
```

- **Worker.Billing**: consome apenas `billing-queue`.
- **Worker.Audit**: consome apenas `audit-queue`; as mensagens chegam via topic → subscription → forward.

---

## 2.1 Rodar sem Azure (simulador em memória)

Para testar **sem criar conta no Azure e sem custo**, use o projeto **Simulator**: mesma API (commands/billing, events/order-paid), filas e “topic” em memória, e dois workers rodando no mesmo processo.

```mermaid
flowchart TB
    subgraph Simulator["Simulator (um processo)"]
        HTTP[Cliente HTTP / Postman]
        Api[Web API]
        BQ[(billing-queue em memória)]
        AQ[(audit-queue em memória)]
        WB[BillingProcessor]
        WA[AuditProcessor]
    end
    HTTP -->|POST /commands/billing| Api
    HTTP -->|POST /events/order-paid| Api
    Api --> BQ
    Api --> AQ
    BQ --> WB
    AQ --> WA
```

**Um único comando** (na raiz do repositório):

```powershell
dotnet run --project src/Simulator/Simulator.csproj
```

A API sobe em **http://localhost:5050**. Os endpoints são os mesmos. Use **cURL** (ou importe no **Postman** via *Import → Raw text* colando o cURL).

**Command (billing):**

```bash
curl -X POST http://localhost:5050/commands/billing \
  -H "Content-Type: application/json" \
  -H "X-Correlation-Id: my-corr-123" \
  -d '{"orderId":"ord-001","amount":99.90,"customerId":"cust-1","description":"Teste"}'
```

**Event (order-paid):**

```bash
curl -X POST "http://localhost:5050/events/order-paid?subject=order-paid&priority=high" \
  -H "Content-Type: application/json" \
  -H "X-Correlation-Id: my-corr-456" \
  -d '{"orderId":"ord-002","amount":150,"customerId":"cust-2","paidAtUtc":"2025-01-29T12:00:00Z"}'
```

Respostas **202 Accepted** com `correlationId` e `messageId`. Nos logs: “Billing processado (simulador)” e “Audit registrado (simulador)”. Para simular falha/DLQ, use `amount` negativo no body do command.

---

## 3. Como rodar local (com Azure Service Bus)

### Pré-requisitos

- .NET 8 SDK
- Namespace do Azure Service Bus com as entidades criadas (ver seção 4)

### Variáveis de ambiente

Defina a connection string do Service Bus antes de rodar os projetos.

**Bash / WSL:**
```bash
export ServiceBus__ConnectionString="Endpoint=sb://SEU-Namespace.servicebus.windows.net/;SharedAccessKeyName=...;SharedAccessKey=..."
```

**PowerShell:**
```powershell
$env:ServiceBus__ConnectionString = "Endpoint=sb://SEU-Namespace.servicebus.windows.net/;SharedAccessKeyName=...;SharedAccessKey=..."
```

Ou use **User Secrets** (recomendado em dev):

```bash
cd src/Api.Publisher
dotnet user-secrets set "ServiceBus:ConnectionString" "Endpoint=sb://..."
```

Repita para `Worker.Billing` e `Worker.Audit` (cada um tem seu próprio `UserSecretsId`), ou use variável de ambiente global.

### Iniciar cada serviço

Em terminais separados, na raiz do repositório:

```bash
# Terminal 1 — API
dotnet run --project src/Api.Publisher/Api.Publisher.csproj

# Terminal 2 — Worker Billing
dotnet run --project src/Worker.Billing/Worker.Billing.csproj

# Terminal 3 — Worker Audit
dotnet run --project src/Worker.Audit/Worker.Audit.csproj
```

A API fica em `http://localhost:5000` (ou a porta indicada no launchSettings/console).

---

## 4. Como criar os recursos no Azure

1. **Criar um namespace** (ex.: `sb-demo-xxx`) no portal Azure → Service Bus.
2. Obter a **connection string** do namespace (Shared access policies → RootManageSharedAccessKey ou política com envio/recepção).
3. Criar as **entidades** no namespace (portal, ou script abaixo com Azure CLI):

**Queue**

- Nome: `billing-queue`
- Deixar opções padrão (ou ajustar lock duration, max delivery count, etc.).

**Topic**

- Nome: `orders-topic`

**Subscription com Auto-Forward para uma Queue**

- Criar a **queue** de destino: nome `audit-queue`.
- No topic `orders-topic`, criar uma **subscription**: nome `audit-subscription`.
- Na subscription `audit-subscription`, em **Forward to** (Encaminhar para), definir a queue: `audit-queue` (nome completo ou seleção da queue no mesmo namespace).

Assim, toda mensagem publicada em `orders-topic` que for entregue à subscription `audit-subscription` será automaticamente encaminhada para `audit-queue`, e o Worker.Audit consome só de `audit-queue`.

**Resumo dos nomes**

| Recurso      | Nome exato        |
|-------------|-------------------|
| Queue       | `billing-queue`   |
| Topic       | `orders-topic`    |
| Subscription| `audit-subscription` |
| Queue (forward) | `audit-queue` |

---

## 5. Como testar (cURL / Postman)

**Collection Postman:** importe o arquivo `postman/Service-Bus-Demo.postman_collection.json` no Postman (*Import* → escolha o arquivo). A variável `baseUrl` é `http://localhost:5000` (API Azure); para o **Simulator**, altere para `http://localhost:5050` nas variáveis da collection.

Use os comandos abaixo no terminal ou importe no **Postman** (*Import → Raw text* e cole o cURL).

**Command — POST /commands/billing** (API Azure: porta 5000; Simulator: porta 5050)

```bash
curl -X POST http://localhost:5000/commands/billing \
  -H "Content-Type: application/json" \
  -H "X-Correlation-Id: my-corr-123" \
  -d '{"orderId":"ord-001","amount":99.90,"customerId":"cust-1","description":"Assinatura mensal"}'
```

**Event — POST /events/order-paid**

```bash
curl -X POST "http://localhost:5000/events/order-paid?subject=order-paid&priority=high" \
  -H "Content-Type: application/json" \
  -H "X-Correlation-Id: my-corr-456" \
  -d '{"orderId":"ord-002","amount":150.00,"customerId":"cust-2","paidAtUtc":"2025-01-29T12:00:00Z"}'
```

Resposta esperada: **202 Accepted**, corpo por exemplo:

```json
{
  "correlationId": "my-corr-123",
  "messageId": "..."
}
```

**Payloads JSON de referência**

- **BillingCommand** (`POST /commands/billing`):
  ```json
  {
    "orderId": "ord-001",
    "amount": 99.90,
    "customerId": "cust-1",
    "description": "Assinatura mensal"
  }
  ```

- **OrderPaidEvent** (`POST /events/order-paid`):
  ```json
  {
    "orderId": "ord-002",
    "amount": 150.00,
    "customerId": "cust-2",
    "paidAtUtc": "2025-01-29T12:00:00Z"
  }
  ```

### O que esperar nos logs

- **Api.Publisher**: log de “Command enviado para billing-queue” ou “Evento publicado em orders-topic”, com `MessageId` e `CorrelationId`.
- **Worker.Billing**: “Billing processado” com OrderId, Amount, CustomerId; se enviar `amount < 0`, o worker lança exceção (retry e depois DLQ).
- **Worker.Audit**: “Audit registrado” com OrderId, Amount, PaidAtUtc, Subject (mensagens que vieram do topic via subscription → audit-queue).

---

## 6. Por que Topic → Queue é melhor em produção?

- **Isolamento**: cada subscription pode encaminhar para uma queue dedicada; um consumidor lento não bloqueia os outros.
- **Reprocessamento**: você pode pausar a subscription ou trabalhar na DLQ da queue de destino sem afetar outras subscriptions.
- **Escalabilidade**: pode escalar o número de instâncias do Worker.Audit (consumindo da `audit-queue`) de forma independente de outros assinantes do mesmo topic.
- **Controle de throughput**: PrefetchCount e MaxConcurrentCalls são configurados por processor (por queue), não por topic.

---

## 7. Próximos passos (conceitos, sem implementação aqui)

- **Outbox pattern**: em vez de publicar direto no Service Bus na mesma transação do negócio, gravar o “evento a publicar” em uma tabela Outbox na mesma transação; um processo separado lê a Outbox e envia para o Service Bus, garantindo “at-least-once” e consistência com o banco.
- **DLQ reprocessing**: ler mensagens da Dead-Letter Queue, corrigir (ou decidir descartar) e reenviar para a fila principal ou tratar manualmente.
- **Persistência real para idempotência**: trocar o `ConcurrentDictionary` in-memory por Redis (SET key NX) ou por uma tabela SQL com chave única (OrderId + MessageId) para evitar processar duas vezes a mesma mensagem após reinício ou múltiplas instâncias.

---

## 8. Estrutura da solution

```mermaid
flowchart LR
    subgraph Solution["ServiceBusDemo.sln"]
        C[Contracts]
        M[Messaging]
        A[Api.Publisher]
        WB[Worker.Billing]
        WA[Worker.Audit]
        S[Simulator]
    end
    A --> C
    A --> M
    WB --> C
    WB --> M
    WA --> C
    WA --> M
    S --> C
```

| Projeto | Descrição |
|---------|-----------|
| **ServiceBusDemo.Contracts** | DTOs (BillingCommand, OrderPaidEvent, PublishResult) |
| **ServiceBusDemo.Messaging** | Options, ServiceBusClientFactory, ServiceBusPublisher, CorrelationId |
| **Api.Publisher** | Web API (commands/billing, events/order-paid) — Azure |
| **Worker.Billing** | Consumidor da billing-queue (idempotência, falha se amount &lt; 0) |
| **Worker.Audit** | Consumidor da audit-queue (topic → subscription → queue) |
| **Simulator** | API + workers em memória (sem Azure, um processo) |

Raiz: `Dockerfile`, `docker-compose.yml`, `README.md`.

---

## 9. Docker Compose

Não há emulador de Service Bus no Docker; o compose usa **Azure real**. Defina a connection string antes de subir:

```bash
export ServiceBus__ConnectionString="Endpoint=sb://..."
docker-compose up --build
```

A API estará na porta **5000**. Os workers conectam ao mesmo namespace e consomem `billing-queue` e `audit-queue` respectivamente.
