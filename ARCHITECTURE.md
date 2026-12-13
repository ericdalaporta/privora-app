# ARCHITECTURE — Privora 0.2.0

## Stack escolhida e por quê
WPF + C# 5 sobre **.NET Framework 4.8.1** (componente do Windows), compilado com o `csc.exe` embutido —
ver [ADR-0001](docs/adr/0001-stack-wpf-netfx.md). Frente às alternativas mais relevantes:
- vs. **.NET 8–10/WPF**: mesma UI, linguagem moderna, mas exige baixar SDK e distribuir runtime (70–150 MB) ou
  depender de instalação do runtime; aqui o instalador completo tem ~114 KB e nenhum pré-requisito além do Windows 10/11.
- vs. **Tauri/Electron**: multiplataforma, mas trazem cadeias npm/crates (superfície de supply chain e licenças),
  WebView e consumo maior; nenhuma toolchain estava disponível sem download.
- vs. **WinUI 3**: visual mais moderno, porém empacotamento e runtime complexos.
Custo da escolha: C# 5 e tecnologia legada. Mitigação: núcleo isolado e portável.

## Estrutura do repositório
```
build.ps1                      build reprodutível (csc embutido) + verificação estática de APIs de rede
src/Privora.Core/              biblioteca sem UI (exceto decodificação WIC): modelo, armazenamento, PDQ, serviços
  Model.cs Labels.cs Storage.cs Services.cs Reports.cs Templates.cs Catalog.cs AssemblyInfo.cs
  Imaging/Pdq.cs Hashes.cs ImageAnalysis.cs
src/Privora.App/               WPF em código (sem XAML compilado): janela, páginas, diálogos, tema
src/Privora.Setup/             instalador/desinstalador por usuário com payload zip embutido
tests/Privora.Tests/           executor próprio + testes unitários/integração (imagens sintéticas)
tests/Privora.UiTests/         E2E via UI Automation do app real
tests/installer-test.ps1       teste do instalador em pasta isolada
tools/                         make-icon.ps1 (ícone original), screenshots.ps1 (capturas com dados sintéticos)
poc/                           prova de conceito da Fase 03
docs/adr/                      decisões de arquitetura
```

## Módulos e responsabilidades
| Módulo | Responsabilidade |
|---|---|
| `Model` | Incident, TimelineEntry, RemovalRequest, EvidenceRef, AppData/AppSettings (DataContract, schema v1) |
| `SecureStore` | JSON → DPAPI(CurrentUser, entropia) → `PRV1`+blob; escrita atômica; quarentena de arquivo ilegível; WipeAll |
| `Deadlines` | Classificação de prazos (vencido, hoje, próximo, depois); casos encerrados/resolvidos não alertam (`PausedByClosedCases`) |
| `EvidenceService` | SHA-256 por referência e verificação de integridade |
| `ReportExporter` | HTML com escape e CSP restritiva; JSON |
| `NoticeTemplates` | 4 modelos pt-BR (Marco Civil art. 21, denúncia, acompanhamento, foto comum) + avisos |
| `ResourceCatalog` / `IntegrationStatus` | Canais oficiais verificados; estados honestos das integrações; `IProtectionProvider` (sem implementações) |
| `Imaging` | PDQ (porte BSD) com 8 variantes diedrais e recortes 90/80%, dHash, SHA-256, regra de pouca informação, níveis de confiança (`MatchExplain`), agrupamento union-find, modo referência, progresso e cancelamento |
| `ReverseSearchCatalog` / `PhotoPrep` | Buscadores oficiais (Google Lens, Bing, TinEye, Yandex) para o fluxo assistido; inspeção de metadados e cópia limpa em pasta temporária própria (ADR-0007) |
| `SafeLog` | Registro de erros só com data, área e tipo da exceção |
| `Privora.App` | `AppState` (dono dos dados), `MainWindow` (5 abas, Ctrl+1..5; subpáginas de "Mais"), `SearchPage` (internet / pastas), `IncidentsPage` (Meus casos), Prazos, Modelos, Canais de ajuda, Privacidade, diálogos, onboarding |

## Modelo de dados (resumo)
`AppData{SchemaVersion, Settings{OnboardingCompleted, UpcomingDeadlineDays}, Incidents[]}`;
`Incident{Id, Title, Type, Platform, CreatedUtc, UpdatedUtc, DiscoveredOn?, Description, Status, Links[], Timeline[], Requests[], Evidence[]}`.
Datas de calendário sem hora (DiscoveredOn, SubmittedOn, DueOn) são locais; carimbos são UTC.

## Fronteiras de segurança
1. **Disco**: único arquivo cifrado por DPAPI; logs sem conteúdo; relatórios só onde o usuário escolher, com aviso.
2. **Rede**: inexistente. Build falha se APIs de rede aparecerem em `src/`. Links externos: apenas URLs https do catálogo,
   via navegador padrão, após confirmação que mostra o domínio.
3. **Arquivos do usuário**: evidências e imagens só são lidas (hash/miniatura); nunca copiadas ou modificadas.
4. **Instalação**: por usuário (`asInvoker`), sem admin; desinstalação remove apenas arquivos do manifesto.

## Tratamento de erros
Exceções tipadas (`StoreException` com código). A UI converte em mensagens compreensíveis, preserva dados em memória
quando salvar falha, nunca apaga arquivo de dados ilegível (quarentena), e um manipulador global evita encerramento
abrupto. Instância única por pasta de dados (mutex) evita gravações concorrentes.

## Estratégia de testes
Ver [ADR-0006](docs/adr/0006-testes.md) e [TEST_REPORT.md](TEST_REPORT.md): unitários/integração (28), E2E UIA (13),
instalador (17), verificação estática de rede, desempenho do hash.

## Distribuição
`build.ps1 -Target all` → `dist/Privora-Setup-0.2.0.exe` + `SHA256SUMS.txt`. Ver [ADR-0005](docs/adr/0005-instalador-proprio.md).
Sem assinatura de código (custo) → aviso do SmartScreen documentado no README.
