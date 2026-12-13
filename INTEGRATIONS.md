# INTEGRATIONS — Integrações externas

Data de verificação: 2026-12-11. Estados possíveis no app:
- **Encaminhamento oficial** — o Privora apenas abre o site oficial no navegador após clique do usuário.
  Nenhum dado é enviado pelo Privora.
- **Integração automática** — troca de dados via API. **Nenhuma está disponível hoje.**

| Serviço | Integração oficial existe? | Quem pode usar | Uso comercial | Parceria | Dados enviados pelo Privora | Custo | Adequação | Estado no app |
|---|---|---|---|---|---|---|---|---|
| StopNCII.org | Hash sharing só para **plataformas** parceiras; sem API pública para apps | Adultos (vítimas) via site; plataformas via formulário | N/A | Sim (plataformas) | Nenhum | Grátis p/ vítima | Prevenção de NCII adulta | Encaminhamento oficial |
| Take It Down (NCMEC) | Lista de hashes p/ plataformas participantes | Conteúdo de < 18 anos | N/A | Sim | Nenhum | Grátis | Menores | Encaminhamento oficial |
| Meta ThreatExchange | API para membros aprovados | Organizações aprovadas | Restrito | Sim | Nenhum | — | Plataformas | Indisponível (bloqueio: elegibilidade) |
| PDQ (código) | Biblioteca aberta | Qualquer um | Sim (BSD-3) | Não | Nenhum (local) | R$ 0 | Similaridade local | **Usado localmente** |
| HMA / ROOST Coop | Software de servidor | Plataformas | Sim (aberto) | Não | — | Infra própria | Moderação de plataformas | Fora de escopo |
| Project Arachnid | Lista p/ hotlines parceiras | Hotlines/agências | Não | Sim | — | — | CSAM | Encaminhamento (Cybertip.ca/SaferNet) |
| Google Busca – remoção de imagens íntimas | Formulário web | Titular ou representante | N/A | Não | Nenhum | Grátis | Desindexação | Encaminhamento oficial |
| SaferNet – Denúncias | Formulário web anônimo | Qualquer pessoa | N/A | Não | Nenhum | Grátis | Denúncia de crimes | Encaminhamento oficial |
| SaferNet – Canal de Ajuda | Chat/e-mail | Crianças/adolescentes e responsáveis (foco) | N/A | Não | Nenhum | Grátis | Orientação | Encaminhamento oficial |
| Chayn | Guias e gerador de cartas (em desenvolvimento) | Sobreviventes | — | Não | Nenhum | Grátis | Orientação (inglês) | Encaminhamento oficial |
| Google Lens / Imagens | Cloud Vision Web Detection (paga, com faturamento); Lens sem API pública | Qualquer pessoa no site | Termos do Google | Não | **Nenhum** (a pessoa envia no site) | 0 no site | Busca reversa | Encaminhamento oficial (ADR-0007) |
| Bing (busca visual) | API aposentada em 11/08/2025 | Qualquer pessoa no site | — | Não | Nenhum | 0 | Busca reversa | Encaminhamento oficial |
| TinEye | API paga | Site grátis p/ uso não comercial | API paga | Não | Nenhum | 0 no site | Cópias e versões editadas | Encaminhamento oficial |
| Yandex Imagens | Search API via Yandex Cloud | Qualquer pessoa no site | — | Não | Nenhum | 0 no site | Cobertura extra (empresa na Rússia, avisado) | Encaminhamento oficial |
Regras de implementação:
1. O catálogo vive em `src/Privora.Core/Resources/Catalog.cs` com URL, descrição, elegibilidade, o que o
   serviço recebe, e data de verificação.
2. Abrir um link exige clique explícito e mostra antes o domínio de destino.
3. A interface `IProtectionProvider` existe para futuras integrações autorizadas; **nenhuma implementação
   simulada** é distribuída — o app mostra "Integração automática indisponível" com o motivo.
