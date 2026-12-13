# HANDOFF — Privora 0.3.0

Data: 2026-12-12. Estado: **versão 0.3.0 funcional, testada neste computador e empacotada em instalador .exe**.
Não publicada, não assinada e não validada em Windows limpo.

## 0.3.0 (Etapas 1 a 8 do plano de continuação)
- Artefato: `dist/Privora-Setup-0.3.0.exe`, com 223.744 bytes. O SHA-256 está em `dist/SHA256SUMS.txt`.
  - Conteúdo: `Privora.exe`, `Privora.Core.dll`, config, LICENSE e avisos.
  - O auxiliar com rede continua fora.
- Testes:
  - unitários 119/119;
  - E2E 34/34;
  - auxiliar 214/214;
  - instalador 30/30, com atualização real 0.2.0 → 0.3.0 e 0.1.0 → 0.3.0 (a versão antiga grava, a nova lê).
- Novidades: aba Foto íntima, dossiê, guia de provas, ponte auxiliar→caso (ADR-0014), checklist de remoção, senha
  opcional, backup cifrado e lembretes (ADR-0015).
- Decisão do proprietário: o auxiliar fica fora do instalador e o modelo futuro é a chave própria (BYOK), registrado
  na ADR-0013.
  - O que mudaria: `docs/ANALISE-AUXILIAR-NO-INSTALADOR.md`.
  - Protocolo de cobertura em sites adultos, **não executado**: `docs/PROTOCOLO-VALIDACAO-COBERTURA.md`.
- Para retomar, leia `docs/PROGRESSO.md` (seções das Etapas 1 a 7).

## Depois da 0.2.0 (não lançado): motor visual local
- `out\bin\Privora.Engine.exe` (`build.ps1 -Target engine`, também incluído no `all`) traz o motor profundo: SHA, PDQ,
  SIFT/RootSIFT, RANSAC e blocos, com 7 estados e evidência. No app, ele roda em "Buscar por imagem" → "Nas minhas pastas" com foto
  de referência ("Análise detalhada", ligada por padrão), com estado, alterações e motivo de cada resultado. A busca por
  grupos continua com PDQ.
- Teste independente: 1.055/1.102 positivos, 0 FP em 185 negativos, p95 de 5 s por consulta contra 47 referências.
  Detalhes em `docs/engine/BENCHMARK_RESULTS.md` e o que funciona onde em `docs/engine/IMPLEMENTATION_STATUS.md`.
- Motor: `privora-engine/1`. O modo rigoroso de blocos (0,70, ADR-0012) é opcional, só na CLI e no NetProbe.
  - Nos 18.376 pares antigos, o modo rigoroso dá 559 acertos e 38 FP (o padrão dá 561 e 173).
  - Ele perde as cópias com tarja grande, e por isso não virou padrão.
- Rede só em `out\netprobe\Privora.NetProbe.exe` (`build.ps1 -Target netprobe`, ADR-0011), fora do instalador:
  - Commons por SHA-1 e Openverse por texto;
  - busca visual em catálogo limitado (`catalog-*`): 91/94 páginas certas no 1º lugar e 1/30 falso alerta (revisão);
  - TinEye testado só no sandbox oficial (resultados fictícios); produção exige conta paga;
  - Cloud Vision: adaptador real depois desta etapa (ver a seção seguinte).
- Fase A (dossiê para advogado e fluxo de foto íntima) continua pausada; ver docs/PROGRESSO.md.

## Depois da 0.2.0 (não lançado): auxiliar "Buscar na internet" e Multibusca
- O app ganhou o botão "Buscar na internet", que só abre `Privora.VisionHelper.exe` (ADR-0013). O app continua sem rede.
- O auxiliar (`tools/vision-helper`, WinForms) tem quatro abas:
  - configuração da chave no Gerenciador de Credenciais;
  - teste com controles públicos;
  - busca da foto própria com confirmação a cada envio;
  - Multibusca: Vision, Commons e Wikipédias PT/EN, modo estrito R$ 0 por padrão e contato Wikimedia editável.
- Prévia portátil: `build.ps1 -Target vision -PreviewDir out\multi`. Fica fora do `all` e do instalador.
- Lote real do Vision com controles públicos: 8/8 como esperado. Nada foi testado com conteúdo adulto.
- Especificação e estado em `docs/MULTIBUSCA.md`; fornecedores em `docs/PROVEDORES.md`; panorama completo em
  `docs/RELATORIO-PRIVORA.html`; plano de continuação em `docs/PROMPT-CONTINUACAO-OPUS.md`.

## O que mudou na 0.2.0
- Interface refeita em torno de **Buscar por imagem**, **Meus casos** e **Prazos**: 5 abas, linguagem simples,
  arrastar e soltar, prévia, progresso, cancelamento, estados vazios e próximos passos.
- Busca reversa na internet por **fluxo assistido** (ADR-0007). Não existe API oficial gratuita que inclua o Google:
  Cloud Vision exige faturamento, a API do Bing foi aposentada e as do TinEye e do Yandex são pagas ou exigem conta.
  Scraping é proibido pelos Termos do Google. O Privora prepara uma cópia limpa e abre o site oficial; a pessoa envia.
- Correções pedidas, todas com teste de regressão: temporário dos relatórios, limite do nome, alerta de caso encerrado,
  recorte, rotação e espelho, falsos positivos em imagens chapadas, Ctrl+1 e diálogos. Detalhes em TEST_REPORT.
- Revisão independente de privacidade do fluxo web: 9 achados, todos corrigidos.
- Artefato: `dist/Privora-Setup-0.2.0.exe` (135.168 bytes, SHA-256 `0eb38a4f…e3e2`, completo em `dist/SHA256SUMS.txt`).
- Testes: **42/42** unitários, **22/22** E2E e **26/26** de instalador, incluindo atualização 0.1.0 → 0.2.0.

## Como retomar
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Target all
```
```powershell
.\out\bin\Privora.UiTests.exe
```
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\installer-test.ps1
```
Os testes E2E usam o teclado: não use o computador enquanto rodam. Arquivos `.ps1` em UTF-8 **com BOM**.
Fontes C# limitadas a C# 5. Git portátil: `& "$env:USERPROFILE\Tools\PortableGit\cmd\git.exe"`.

## GitHub
Repositório **privado** do proprietário no GitHub (`origin`), ramo `main` acompanhando `origin/main`.
Push pelo Git Credential Manager: `git -c credential.helper= -c credential.helper=manager push`. Nunca use force push nem
torne o repositório público sem autorização. O histórico foi reescrito antes do primeiro push para remover o ícone
gerado; detalhes e mapeamento de commits em docs/PROGRESSO.md.

## Bloqueios (dependem do proprietário)
| # | Bloqueio | Impacto | O que destrava |
|---|---|---|---|
| 1 | Sem validação em Windows limpo | Requisito antes de distribuir; atalhos, "Aplicativos" e SmartScreen não testados | VM limpa e autorização para testar nela |
| 2 | Sem assinatura de código | SmartScreen alerta; integridade só por SHA-256 | Orçamento (OV ~US$ 150–300/ano) |
| 3 | ~~Licença do Privora indefinida~~ | GPL-3.0 desde 2026-12-12 (ADR-0016) | Ao distribuir: entregar o código-fonte |
| 4 | Upload real nos buscadores não testado | Experiência de colar/arrastar em cada site não verificada | Teste manual do proprietário com foto comum própria |
| 5 | PDQ bit a bit não verificado | Sem interoperabilidade com bancos de hashes | Autorizar download dos vetores oficiais |
| 6 | STF Tema 987 não verificado | Modelos citam só o art. 21 | Revisão jurídica |

## Limitações conhecidas
- Quem usa a mesma conta do Windows consegue abrir o app.
- Exclusão segura não garantida em SSD, backup ou cópias de sombra.
- Se o navegador mantiver a cópia limpa aberta, ela só é apagada ao fechar ou abrir o Privora de novo.
- Robustez a recorte e rotação medida em imagens sintéticas; recortes acima de ~20% ou rotações não múltiplas de
  90° não são cobertos. PDQ ignora o canal alfa.
- Narrador, alto contraste e escala de 125–200% ainda sem teste manual.
- A pasta `%LOCALAPPDATA%\Privora` pré-existente, de outra instalação, **não foi tocada**.

## Próximos passos sugeridos (ordem)
1. Teste manual do proprietário: uma busca real com foto comum própria em cada buscador; Narrador e alto contraste.
2. Validar o instalador em VMs Windows 10 e 11 limpas (com atalhos e registro).
3. Decidir a licença; avaliar assinatura de código antes de qualquer distribuição.
4. BACKLOG P1: bloqueio opcional por senha, backup cifrado, lembretes de prazo.

Nenhuma denúncia, contratação, envio de dados pessoais ou instalação global foi feita.
