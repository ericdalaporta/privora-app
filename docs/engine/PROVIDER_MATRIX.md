# Matriz de provedores (2026-12-12)

O estado vale para **esta versão**. Os níveis de custo vão de A a E:
- **A**: local ou gratuito, sem cobrança;
- **B**: cota gratuita recorrente, sem cobrança automática;
- **C**: créditos promocionais;
- **D**: risco de cobrança;
- **E**: só pago.

Fonte no código: `ProviderRegistry` (`src/Privora.Core/Providers.cs`); comando `Privora.Engine.exe providers`.

| Provedor | Entrada → saída | Nível | Envia imagem? | Estado nesta versão | Implementado | Por quê | Rótulo da evidência |
|---|---|---|---|---|---|---|---|
| Pastas autorizadas | arquivo local → arquivo | A | não | AVAILABLE | sim | código próprio | VERIFIED_BY_IMPLEMENTATION (testes `ProviderTests`, `ComparerTests`) |
| Motor visual local | arquivo → veredito | A | não | AVAILABLE | sim | ADR-0009 | VERIFIED_BY_IMPLEMENTATION (benchmark) |
| Wikimedia Commons API (SHA-1) [execuções de 2026-12-12 sem contato no User-Agent; agora exige contato] | bytes do arquivo → SHA-1 → página de descrição e arquivo | A | não (envia só o hash) | no app: POLICY_UNVERIFIED; na ferramenta isolada: funciona | só em `tools/netprobe` (`commons`, `commons-sha1-*`) | índice único, só cópias byte a byte hospedadas no Commons; o hash revela qual arquivo a pessoa tem | **VERIFIED_BY_IMPLEMENTATION** em 2026-12-12: consulta só pelos bytes (sem nome, URL, metadados ou gabarito) → 4/4 originais achados com página HTTP 200, 0 resultados para 2 recomprimidas, 1 miniatura e 1 negativo sintético (`results/commons-sha1`) |
| Openverse API | texto → obras | A | não | no app: UNSUPPORTED (não é busca reversa); na ferramenta isolada: funciona | só em `tools/netprobe` | descoberta por texto, não por imagem | **VERIFIED_BY_IMPLEMENTATION** em 2026-12-12: busca "sunflower", 8 resultados com licença aberta, imagem baixada e versão modificada localmente reconhecida pelo motor |
| Commons globalusage | título achado por SHA-1 → páginas Wikimedia que incorporam o mesmo arquivo | A | não | na ferramenta isolada: implementado, **bloqueado** sem contato do operador | sim, só em `tools/netprobe` (`commons-globalusage`) | só usos do mesmo arquivo dentro da Wikimedia; não vê republicação independente nem sites externos; exige `PRIVORA_NETPROBE_CONTACT` | VERIFIED_BY_IMPLEMENTATION (contrato simulado, 31/31) em 2026-12-12; **nenhuma consulta real** |
| Google Cloud Vision Web Detection | imagem → páginas e arquivos | C (teste gratuito de US$ 300/90 dias; depois D) | **sim** | DISABLED no app; na ferramenta isolada: adaptador real, aguardando credencial | sim, só em `tools/netprobe` (`vision`, `vision-selftest`) | único candidato oficial a R$ 0; compatibilidade com material íntimo não comprovada. Credencial `Privora/GoogleVision` | VERIFIED_BY_IMPLEMENTATION (contrato simulado, 34/34) em 2026-12-12; **nenhuma busca real ainda** |
| TinEye API | imagem → páginas | E | **sim** | DISABLED no app; na ferramenta isolada: sandbox oficial funciona, produção bloqueada | adaptador real só em `tools/netprobe` (`tineye-sandbox`, `tineye`) | só pago (pacote de buscas); o sandbox gratuito devolve sempre resultados fictícios. Conta necessária: TinEye API com pacote comprado; credencial `Privora/TinEye` no Gerenciador de Credenciais | **VERIFIED_BY_IMPLEMENTATION (contrato)** em 2026-12-12: sandbox oficial respondeu a busca por URL e por upload sintético com o mesmo conjunto fictício; nenhuma busca real |
| Catálogo limitado (Openverse + Commons) | imagem → página de origem, só dentro do índice local | A | não (consulta desconectada) | na ferramenta isolada: funciona | só em `tools/netprobe` (`catalog-*`) | busca visual real, mas limitada às imagens adquiridas antes; não cobre a internet | **VERIFIED_BY_IMPLEMENTATION** em 2026-12-12: 91/94 no 1º lugar; 1 falso alerta (revisão) em 30 ausentes no padrão, 0 no modo rigoroso (`CATALOG_SEARCH.md`) |
| Yandex Cloud Search API (search_by_image) | imagem → páginas | D | **sim** | não avaliado em teste | não | exige conta de faturamento ativa ou em teste | VERIFIED_BY_DOCUMENTATION (yandex.cloud/en/docs/search-api, 2026-12-12) |
| Bing Visual Search | imagem → páginas | — | — | indisponível | não | API aposentada em 2025 | VERIFIED_BY_DOCUMENTATION (pesquisa de 2026-12-12) |
| SerpApi (Google Lens) | URL de imagem → páginas | B | **sim** (URL pública) | POLICY_UNVERIFIED | não | revende resultados do Google; conformidade com os termos não comprovada; cota não verificada nesta sessão | UNKNOWN |
| Brave Search API | texto → páginas | B | não | UNSUPPORTED | não | sem busca reversa por imagem documentada | UNKNOWN |
| StopNCII.org | (site da própria pessoa) | A | não (hash no aparelho) | UNSUPPORTED | não | sem API pública para terceiros; o app só encaminha | VERIFIED_BY_DOCUMENTATION (stopncii.org/faq) |
| Google Lens / Bing / TinEye / Yandex (sites) | uso manual | A | sim, pela própria pessoa | UNSUPPORTED (como API) | fluxo assistido (ADR-0007) | abrir uma página não é integração nem prova de busca | VERIFIED_BY_IMPLEMENTATION (fluxo assistido testado em v0.2) |

## Regras aplicadas pelo código
- `CanRunAutomatically` exige que o provedor esteja implementado, `AVAILABLE` e no nível A ou B.
- Teste `RegistryOnlyRunsImplementedLocalProviders`: nenhum provedor que envia imagem está `AVAILABLE`, e nenhum
  provedor remoto se declara implementado.
- Resultado local nunca é apresentado como descoberta na internet. Busca vazia não prova que a imagem não existe na web.
