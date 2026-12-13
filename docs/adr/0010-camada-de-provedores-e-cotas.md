# ADR-0010: camada de provedores, cotas e orçamento zero

- Status: aceito (2026-12-12)
- Contexto: a diretiva do motor pede uma arquitetura extensível para provedores externos de descoberta, com controle
  rígido de custos (só os níveis A e B ligados por padrão). Ao mesmo tempo:
  - a ADR-0001 proíbe APIs de rede no código e no binário (o build verifica);
  - a ADR-0008 proíbe enviar imagens íntimas a terceiros.
- Alternativas:
  1. implementar conectores HTTP agora (Commons, Openverse, Vision), o que viola a ADR-0001 e exige decisão do proprietário;
  2. processo auxiliar separado com rede, isolado do app, com outra ADR e outra verificação de build;
  3. **contratos, registro de capacidades e gestor de cotas sem rede, com o estado honesto de cada provedor**.
- Decisão: opção 3 (`src/Privora.Core/Providers.cs`):
  - Interfaces: `IImageProvider`, `IVisualMatchingEngine`, `IImageFingerprintExtractor`, `IGeometricVerifier`,
    `IMatchClassifier`, `ISimilarityIndex`, `IProviderCapabilityRegistry`, `ICandidateDiscoveryProvider`.
  - Implementações locais testadas: pastas, motor visual e índice PDQ.
  - `ProviderCapability` traz:
    - identificador, versão, entradas/saídas e autenticação;
    - cota, nível de custo, risco de cobrança e retenção;
    - uso comercial e política para conteúdo sensível;
    - envio externo, URL oficial e data da verificação;
    - estado (`AVAILABLE` … `EXPERIMENTAL`) e `ImplementedInThisBuild`.
  - `CanRunAutomatically` só libera provedor implementado, `AVAILABLE` e de nível A ou B.
  - `QuotaManager`:
    - reserva antes da chamada, depois confirma ou libera;
    - contabilidade atômica sob trava;
    - zera no mês UTC;
    - chave de idempotência;
    - limite por minuto e disjuntor;
    - recuo exponencial com variação aleatória;
    - orçamento rígido: com orçamento R$ 0, nada acima da cota gratuita é reservado;
    - persistência cifrada com DPAPI.
- Consequências: (+) a estrutura existe e está testada. Nada que envie imagem aparece como disponível, e nenhum botão
  vira "integração". (−) Não há descoberta automática na internet nesta versão. Os conectores Commons/Openverse/Vision
  ficam `BLOCKED` até o proprietário decidir sobre o processo auxiliar com rede (opção 2), com nova ADR, credenciais via
  Windows Credential Manager e teste em conta própria.
