# Gestão de cotas e orçamento

Implementado em `QuotaManager` (`src/Privora.Core/Providers.cs`). Status: IMPLEMENTED_AND_TESTED (testes
`ProviderTests.QuotaReservesCommitsAndResetsMonthly` e `QuotaBlocksSpendingRateAndOpensCircuit`). Ainda não há provedor
real usando o gestor (ver `PROVIDER_MATRIX.md`).

| Controle | Como funciona |
|---|---|
| Política obrigatória | provedor sem `QuotaPolicy` é bloqueado |
| Cota mensal rígida | `MonthlyLimit` por mês UTC; zera sozinha quando o mês muda |
| Orçamento rígido | com `CostPerUnitAboveFree > 0` e `HardBudget = 0`, nada além da cota gratuita é reservado ("orçamento R$ 0 impede cobrança") |
| Reserva | `TryReserve` desconta da cota **antes** da chamada; `Commit` contabiliza, `Release` devolve se a chamada não aconteceu |
| Contabilidade atômica | tudo sob uma trava; uso persistido a cada confirmação |
| Idempotência | chave por pedido; um pedido já confirmado com sucesso não é repetido nem cobrado de novo |
| Limite por minuto | janela deslizante de 60 s (`MaxPerMinute`) |
| Disjuntor | `FailuresToOpenCircuit` falhas seguidas bloqueiam por `CircuitOpenFor` |
| Recuo exponencial | `Backoff(attempt, base, cap)` com variação aleatória total, limitado ao teto |
| Persistência | arquivo cifrado com DPAPI (CurrentUser); gravação atômica via arquivo temporário e `File.Replace` |

## Limitações
- Se o arquivo de uso estiver corrompido, o uso recomeça em zero. Com dinheiro em jogo, isso pede revisão quando existir
  um provedor pago (hoje nenhum gasta).
- A contabilidade é local: não substitui o painel de faturamento do provedor, que deve ter alerta e limite próprios.
