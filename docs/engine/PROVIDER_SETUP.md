# Configuração de provedores

## Estado atual
Esta versão **não tem conectores de rede**. O build falha se aparecer API de rede no código ou nos binários (ADR-0001).
Os provedores externos existem só como contratos e registros de capacidade (ADR-0010). Nada para configurar hoje.

## O que seria preciso para ligar um provedor (READY_FOR_CREDENTIALS no futuro)
1. **Decisão do proprietário**: nova ADR autorizando um processo auxiliar separado com rede (`Privora.Connector.exe`).
   - O app principal continua sem rede.
   - A comunicação com o auxiliar é local, sem porta aberta.
   - A verificação de rede do build continua valendo para `Privora.exe` e `Privora.Core.dll`.
2. **Escolha de provedor nível A ou B** em `PROVIDER_MATRIX.md`, com termos de uso e política de retenção relidos na data.
3. **Nunca enviar imagem íntima** a provedor genérico (ADR-0008). Para material íntimo só servem:
   - cálculo local;
   - hash enviado a serviço especializado com política verificada (StopNCII, feito pela própria pessoa).
4. **Credencial** no Gerenciador de Credenciais do Windows (ver `CREDENTIALS_GUIDE.md`); nunca em `.env`, código ou log.
5. **Cota e orçamento** registrados no `QuotaManager` (ver `QUOTA_MANAGEMENT.md`); orçamento padrão R$ 0.
6. **Teste com conta própria e dados sintéticos** antes de marcar `AVAILABLE`, e registro em `IMPLEMENTATION_STATUS.md`.

## Wikimedia Commons (primeiro candidato, nível A)
- Uso: conferir se uma foto **não íntima** da própria pessoa já foi publicada no Commons, comparando o SHA-1 calculado
  localmente.
- Limite: só encontra cópias byte a byte, não versões editadas.
- Dados enviados: só o SHA-1, com User-Agent identificável conforme a política da Wikimedia.
- Estado: BLOCKED (falta a decisão do item 1).
