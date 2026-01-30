# Guia rápido: usar o Azure Service Bus com este projeto

**Quer testar sem Azure e sem custo?** Use o **Simulator**: na raiz do repositório, rode `dotnet run --project src/Simulator/Simulator.csproj`. A API sobe em http://localhost:5050 com os mesmos endpoints; filas e topic são em memória. Veja a seção **2.1 Rodar sem Azure** no [README.md](../README.md).

---

## 1. Criar o namespace no Azure

1. Acesse [portal.azure.com](https://portal.azure.com) e entre na sua conta.
2. **Criar um recurso** → procure por **Service Bus** → **Criar**.
3. Preencha:
   - **Assinatura** e **Grupo de recursos** (crie um se quiser, ex.: `rg-servicebus-demo`).
   - **Namespace**: nome único, ex. `sb-demo-seunome`.
   - **Localização**: ex. Brazil South.
   - **Tipo de preço**: Basic ou Standard (Standard é necessário para **Topics**).
4. Clique em **Revisar + criar** → **Criar**.

---

## 2. Obter a connection string

1. No portal, abra o **namespace** do Service Bus que você criou.
2. No menu à esquerda: **Configurações** → **Políticas de acesso compartilhado**.
3. Clique em **RootManageSharedAccessKey** (ou crie uma política com permissão **Enviar** e **Ouvir**).
4. Copie a **Cadeia de conexão primária**. Ela tem a forma:
   ```text
   Endpoint=sb://SEU-NAMESPACE.servicebus.windows.net/;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=...
   ```

Guarde essa string em um lugar seguro (não commite no Git).

---

## 3. Criar as entidades (filas e topic)

Relacionamento entre as entidades no namespace (Mermaid):

```mermaid
flowchart LR
    subgraph Namespace["Namespace Service Bus"]
        BQ[(billing-queue)]
        OT[(orders-topic)]
        SUB[audit-subscription\nForward to →]
        AQ[(audit-queue)]
    end
    OT --> SUB
    SUB --> AQ
```

- **billing-queue**: fila independente; a API envia commands; o Worker.Billing consome.
- **orders-topic**: topic; a API publica eventos.
- **audit-subscription**: subscription do topic, com **Forward to** = `audit-queue`.
- **audit-queue**: fila de destino do forward; o Worker.Audit consome.

No portal Azure, no mesmo namespace, no menu à esquerda:

### 3.1 Fila `billing-queue`

1. **Entidades** → **Filas** → **+ Fila**.
2. **Nome**: `billing-queue`.
3. Deixe o restante padrão → **Criar**.

### 3.2 Fila `audit-queue`

1. **Entidades** → **Filas** → **+ Fila**.
2. **Nome**: `audit-queue`.
3. **Criar**.

### 3.3 Tópico `orders-topic`

1. **Entidades** → **Tópicos** → **+ Tópico**.
2. **Nome**: `orders-topic`.
3. **Criar**.

### 3.4 Subscription `audit-subscription` (encaminhando para `audit-queue`)

1. Clique no tópico **orders-topic**.
2. Em **Entidades**, clique em **Assinaturas** → **+ Assinatura**.
3. **Nome**: `audit-subscription`.
4. Em **Encaminhar mensagens para** (ou **Forward to**), marque **Fila** e selecione **audit-queue**.
5. **Criar**.

Pronto: mensagens publicadas em `orders-topic` serão entregues à subscription e automaticamente encaminhadas para `audit-queue`.

---

## 4. Configurar a connection string no projeto

Escolha **uma** das opções abaixo.

### Opção A — Variável de ambiente

**Bash / WSL / Linux / macOS:**
```bash
export ServiceBus__ConnectionString="Endpoint=sb://SEU-NAMESPACE.servicebus.windows.net/;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SUA_CHAVE"
```

**PowerShell (Windows):**
```powershell
$env:ServiceBus__ConnectionString = "Endpoint=sb://SEU-NAMESPACE.servicebus.windows.net/;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SUA_CHAVE"
```

Rode a API e os workers no mesmo terminal (ou em outros terminais onde a variável estiver definida).

### Opção B — User Secrets (recomendado em desenvolvimento)

Na raiz do repositório (`AzureServiceBus`):

```powershell
# API
dotnet user-secrets set "ServiceBus:ConnectionString" "Endpoint=sb://SEU-NAMESPACE...;SharedAccessKey=..." --project src/Api.Publisher/Api.Publisher.csproj

# Worker Billing
dotnet user-secrets set "ServiceBus:ConnectionString" "Endpoint=sb://SEU-NAMESPACE...;SharedAccessKey=..." --project src/Worker.Billing/Worker.Billing.csproj

# Worker Audit
dotnet user-secrets set "ServiceBus:ConnectionString" "Endpoint=sb://SEU-NAMESPACE...;SharedAccessKey=..." --project src/Worker.Audit/Worker.Audit.csproj
```

Substitua `Endpoint=sb://...` pela connection string completa.

### Opção C — appsettings (apenas para teste local, não commitar a chave)

Em `src/Api.Publisher/appsettings.Development.json` (e nos workers, em `appsettings.Development.json`):

```json
{
  "ServiceBus": {
    "ConnectionString": "Endpoint=sb://SEU-NAMESPACE...;SharedAccessKey=..."
  }
}
```

Adicione `appsettings.Development.json` ao `.gitignore` se contiver a chave, ou use sempre User Secrets.

---

## 5. Rodar a aplicação

Abra **três** terminais na pasta do projeto e execute:

**Terminal 1 — API**
```bash
dotnet run --project src/Api.Publisher/Api.Publisher.csproj
```

**Terminal 2 — Worker Billing**
```bash
dotnet run --project src/Worker.Billing/Worker.Billing.csproj
```

**Terminal 3 — Worker Audit**
```bash
dotnet run --project src/Worker.Audit/Worker.Audit.csproj
```

A API fica em `http://localhost:5000`.

---

## 6. Testar (cURL / Postman)

Use os comandos abaixo no terminal ou importe no **Postman** (*Import → Raw text* e cole o cURL).

### Command (billing-queue → Worker.Billing)

```bash
curl -X POST http://localhost:5000/commands/billing \
  -H "Content-Type: application/json" \
  -H "X-Correlation-Id: my-corr-123" \
  -d '{"orderId":"ord-001","amount":99.90,"customerId":"cust-1","description":"Teste"}'
```

Resposta esperada: **202 Accepted** com JSON `{"correlationId":"...","messageId":"..."}`.

### Event (orders-topic → audit-queue → Worker.Audit)

```bash
curl -X POST "http://localhost:5000/events/order-paid?subject=order-paid&priority=high" \
  -H "Content-Type: application/json" \
  -H "X-Correlation-Id: my-corr-456" \
  -d '{"orderId":"ord-002","amount":150.00,"customerId":"cust-2","paidAtUtc":"2025-01-29T12:00:00Z"}'
```

Resposta esperada: **202 Accepted** com `correlationId` e `messageId`.

Nos logs: **Worker.Billing** → `Billing processado. OrderId=ord-001...`; **Worker.Audit** → `Audit registrado. OrderId=ord-002...`.

---

## Problemas comuns

| Problema | O que fazer |
|----------|-------------|
| Erro de conexão / "Unauthorized" | Conferir se a connection string está correta e sem espaços no início/fim. |
| "Topic not found" ou "Queue not found" | Verificar se os nomes são exatamente: `billing-queue`, `orders-topic`, `audit-queue`, e se a subscription `audit-subscription` existe no topic. |
| Tópicos não aparecem no portal | O namespace precisa estar no **tipo de preço Standard** (não Basic) para usar Topics. |
| Worker não processa nada | Garantir que a subscription `audit-subscription` está com **Forward to** apontando para a fila `audit-queue`. |

Se algo falhar, confira o [README.md](../README.md) na raiz do projeto para mais detalhes e exemplos com cURL.
