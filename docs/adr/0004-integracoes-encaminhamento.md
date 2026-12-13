# ADR-0004 — Integrações externas apenas como encaminhamento oficial

- Status: aceito (2026-12-11)
- Contexto: StopNCII, Take It Down, ThreatExchange e Arachnid só integram plataformas/hotlines parceiras; não há
  API pública para apps de vítimas (INTEGRATIONS.md). A diretiva proíbe integração fictícia ou dados simulados.
- Decisão: o app não faz chamadas de rede. Recursos externos aparecem como "Encaminhamento oficial": mostra
  elegibilidade, o que o serviço recebe, data de verificação e abre o site no navegador após confirmação.
  A interface `IProtectionProvider` existe sem implementações; a tela de integrações mostra o motivo da indisponibilidade.
- Consequências: honestidade e privacidade máximas; valor depende da qualidade do catálogo e dos modelos.
  Verificação estática no build garante ausência de APIs de rede.
