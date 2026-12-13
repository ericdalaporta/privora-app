# TEST_REPORT — Privora 0.3.0

## Versão 0.3.0 (2026-12-12)
Testes rodados nesta máquina de desenvolvimento (Windows 11 IoT Enterprise LTSC 2024, .NET Framework 4.8.1), com
dados sintéticos, transporte simulado e nenhuma chamada real. Esta é a mesma máquina onde o Privora é desenvolvido:
**não é um Windows limpo**.

| Suíte | Comando | Resultado |
|---|---|---|
| Unitários + integração | `build.ps1 -Target all` | **119/119** (17 de `SecurityTests`, 1 de `CoverageNoticeTests`) |
| E2E (UI Automation) | `out\bin\Privora.UiTests.exe` | **34/34** (senha, backup, desbloqueio, lembrete, "Esqueci a senha") |
| Auxiliar e Multibusca | `build.ps1 -Target vision -PreviewDir out\multi3`, depois `--selftest` | **214/214** |
| Instalador, atualização a partir da 0.2.0 | `tests\installer-test.ps1 -Previous dist\anterior-6f0168a\Privora-Setup-0.2.0.exe` | **30/30** |
| Instalador, atualização a partir da 0.1.0 | `tests\installer-test.ps1 -Previous dist\Privora-Setup-0.1.0.exe` | **30/30** |
| Barreira de rede | estática (fonte) + binários do app e do instalador | OK |

O teste de instalador, novo nesta versão:
- instala em caminho com espaços e acentos (`...\Programas de Ação\Privora`);
- confere que nada além dos 5 arquivos previstos foi instalado (o auxiliar com rede fica fora);
- confere que "apagar dados" remove também `privora.dat.senha-esquecida-*`. Esse item falhou antes da correção no
  desinstalador (RED → GREEN);
- na atualização, a versão anterior grava um `privora.dat` real com um caso sintético, usando o próprio
  `Privora.Core.dll`. A 0.3.0 lê esse caso e abre com os dados antigos.

Artefato:
- `dist\Privora-Setup-0.3.0.exe`: 223.744 bytes, versão 0.3.0, cabeçalho PE i386 (código .NET).
- SHA-256 `6a4d09e3e3d7ad7218db3c855201c6b066aff7cb05988bb165da15e308f44c6f`.
- **Assinatura: NotSigned.**
- Conteúdo do pacote: `Privora.exe`, `Privora.exe.config`, `Privora.Core.dll`, `LICENSE.txt`, `THIRD_PARTY_NOTICES.txt`.
  Nenhum log, teste, segredo ou caminho pessoal.
- A 0.2.0 usada como versão anterior é a build arquivada de `6f0168a` (SHA-256 `4974a5bd…8efc`, conferido com o
  `SHA256SUMS.txt` dela).

Pendente:
- Windows limpo (VM nova, usuário comum, sem SDK, rede desligada depois de copiar o instalador), com dados sintéticos:
  1. Confira o SHA-256 e instale a 0.2.0 em um caminho com espaços e acentos.
  2. Abra, crie um caso e feche.
  3. Instale a 0.3.0 por cima e confira que o caso continua lá.
  4. Ative a senha, feche, reabra e teste uma senha errada e depois a certa.
  5. Crie um backup e restaure.
  6. Teste "Esqueci a senha" e a recuperação.
  7. Exporte o relatório.
  8. Desinstale mantendo os dados e reinstale.
  9. Desinstale apagando os dados e confira se sobrou algo.
  10. Observe o SmartScreen e o antivírus.
- Narrador, escala de 125 a 200% e contraste alto nos diálogos novos.
## Linha de base de 2026-12-12 (noite), commit `bf9f828`
Rodada nesta máquina de desenvolvimento, com dados sintéticos, transporte simulado e sem chamada real.

| Suíte | Comando | Resultado |
|---|---|---|
| Unitários + integração (inclui `ProtectionTests`) | `build.ps1 -Target all` | **67/67** |
| Verificação estática e de binários | `build.ps1 -Target all` e `-Target vision` | nenhuma API de rede em `src/`, `Privora.exe`, `Privora.Core.dll`, `Privora.Engine.exe` e instalador |
| E2E (UI Automation) | `out\bin\Privora.UiTests.exe` | **24/24** em ~40 s, depois da correção abaixo |
| Auxiliar e Multibusca | `out\multi2\Privora.VisionHelper.exe --selftest` | **121/121** |
| NetProbe | `vision-selftest`, `vision-batch-selftest`, `commons-sha1-selftest`, `globalusage-selftest` | **51/51**, **35/35**, **24/24**, **31/31** |
| Instalador | `tests\installer-test.ps1` | não rodado nesta linha de base |

Correção do E2E: a espera pela janela ao reabrir o app estourava (19/20, reproduzido 3 vezes). O app ficava pronto em
cerca de 200 ms. A busca de janelas pela árvore inteira da área de trabalho levava ~12 s por tentativa com outros
programas abertos. Agora ela começa nas janelas do próprio processo (`bf9f828`).

Os resultados da 0.2.0 abaixo ficam como registro histórico.

Data da execução: 2026-12-12. Todos os dados de teste são **sintéticos**: textos fictícios, domínios `.invalid`,
imagens geradas por código e metadados EXIF/XMP inventados ("CameraSinteticaZZ"). Nenhum dado pessoal, credencial,
foto real ou material íntimo foi usado. Nenhuma foto foi enviada a buscador algum.

## Ambiente
- Windows 11 IoT Enterprise LTSC 2024 (10.0.26100), PowerShell 5.1, .NET Framework 4.8.1 (release 533509).
- Compilador: `csc.exe` 4.8.9221 do próprio .NET Framework (C# 5). Nenhum SDK, pacote ou download.
- **Não é um Windows limpo**: é a máquina de desenvolvimento. Ver "Não verificado".

## Resultado consolidado
| Suíte | Comando | Resultado |
|---|---|---|
| Verificação estática (fonte) | `build.ps1 -Target all` | nenhuma API de rede em `src/` |
| Unitários + integração | `build.ps1 -Target all` (`Privora.Tests.exe`) | **42/42 PASS** (5,9 s) |
| E2E de interface (UI Automation) | `out\bin\Privora.UiTests.exe` | **22/22 PASS** |
| Verificação de binários | `build.ps1` (etapa setup) | nenhuma referência de rede em `Privora.Core.dll`, `Privora.exe`, instalador |
| Instalador | `tests\installer-test.ps1 -Previous <Privora-Setup-0.1.0.exe>` | **26/26 PASS** (inclui atualização 0.1.0 → 0.2.0) |

Artefato: `dist\Privora-Setup-0.2.0.exe`, 135.168 bytes,
SHA-256 `0eb38a4f2e62c47506b2f4ac0d8278f33d473f05b0c905cdfab842d99b28e3e2` (confere com `dist\SHA256SUMS.txt`).
O build não é determinístico (o `csc` do .NET Framework não aceita `/deterministic`): recompilar gera outro hash.

## Correções pedidas, com teste de regressão
| Problema relatado | Antes | Depois | Teste |
|---|---|---|---|
| `Reports.WriteFile` usava `.tmp` fixo e apagava arquivo vizinho | vizinho `<nome>.tmp` apagado | temporário único (`.<nome>.<guid>.privora-tmp`, `CreateNew`); só o próprio temporário é removido | `ReportTests.WriteFileNeverTouchesNeighborTmpFile` |
| Título aceitava 220 caracteres e cortava para 200 em silêncio | corte silencioso | campo limita a 200 ao digitar; colado/automação acima do limite é recusado com a mensagem "O nome do caso tem 220 caracteres. O limite é 200…"; texto não é cortado | `LimitTests.TitleOver200…`, E2E "Nome com 220 caracteres" |
| Caso encerrado ainda mostrava alerta de prazo sem explicação | alerta | casos encerrados/resolvidos não geram alerta; aviso ao encerrar, nota no caso e em Prazos ("N pedidos de casos encerrados não geram alerta"); reabrir volta a alertar | `DeadlineTests.ClosedOrResolved…`, E2E "Caso encerrado" |
| Recorte de 5% por borda, rotação 90° e espelho: 0/12 | 0/12 cada | **12/12 cada** (pior distância 2, 2 e 0) | `RobustnessTests.CropRotationAndMirror…` |
| 5 imagens de cor chapada: 10/10 pares falsos, até no modo rigoroso | 10/10 | **0 pares** nos limiares 20, 31 e 45; as 5 marcadas como "pouca informação" e explicadas; cópia exata de imagem chapada ainda é achada (SHA-256) | `RobustnessTests.FlatColorImages…` |
| Transformações não podem aumentar falsos positivos | — | 48 imagens (12 originais × 4 versões) → exatamente 12 grupos homogêneos; menor distância entre imagens diferentes, com variantes: 100 (limiar de transformações 24) | `RobustnessTests.TransformsDoNotMerge…` |
| Ctrl+1 com alterações não salvas e diálogos de confirmação | — | Cancelar mantém, Não descarta; excluir caso: Não mantém, Sim exclui; apagar tudo: Cancelar mantém, APAGAR apaga; abrir buscador: Não abre nada | E2E |

Nível de confiança mostrado ao lado de cada resultado da busca nas pastas: **Cópia idêntica** (SHA-256), **Muito
parecida** (distância PDQ ≤ 15), **Parecida** (≤ limiar escolhido, padrão 31) e **Possível versão alterada**
(girada/espelhada/recortada, ≤ 24), com a transformação detectada e a distância. Desempenho: 26,1 imagens/s
(1024×768, 1 thread; era 38,0 antes das variantes giradas e recortadas).

## Unitários e integração (42)
Catálogo (3) · Comparador (3) · Prazos (2) · Evidências (2) · Limites (1) · PDQ (7) · Relatórios (4) ·
Robustez (3) · Armazenamento (8) · Modelos (3) · Busca na web (6): a cópia limpa remove localização, câmera e data e
mantém a imagem (PDQ ≤ 8); aplica a orientação EXIF; XMP ou texto de PNG sem EXIF também são avisados e removidos;
exclusão de pasta temporária recusa caminhos fora da pasta do Privora; buscadores são páginas HTTPS oficiais sem
endpoint de upload.

## E2E de interface (22)
Onboarding · navegação pelas 5 abas, subpáginas de "Mais", "Voltar para Mais" e Ctrl+5 · estados vazios com próximo
passo · nome com 220 caracteres · criar caso · alterações não salvas com Ctrl+1 · editar · excluir (Não/Sim) · pedido
com prazo vencido · prazo vencido em Prazos e no Início · encerrar caso pausa e explica o alerta, reabrir volta ·
modelo de texto · **busca na internet**: buscadores desabilitados antes da foto e da confirmação, prévia com nome,
aviso de dados ocultos, "Não" não abre nada, "Sim" anuncia "1 de 4", cópia limpa sem a marca sintética e original
intacto · criar caso com os links encontrados (duplicado removido) · **busca nas pastas**: 6 imagens, 1 grupo com a
versão girada, imagem lisa explicada, confirmação pedida a cada busca · fechar · cópia temporária apagada ao fechar ·
reabrir com dados persistidos · arquivo cifrado · apagar tudo · dados removidos do disco.

Nos testes, `PRIVORA_TEST_MODE=1` + `PRIVORA_TEST_NO_BROWSER=1` impedem abrir navegador, Explorer e mexer na área de
transferência real (as duas variáveis são exigidas).

## Revisão visual
Capturas geradas com `tools\screenshots.ps1 -Photo <foto sintética>` e revisadas: Início, Buscar (internet, com foto,
pastas), Meus casos, Prazos, Mais, Modelos, Canais de ajuda, Privacidade. Corrigido durante a revisão: abas internas com
visual padrão do Windows, cartões do Início com larguras diferentes, seleção azul fora da paleta, texto encostado no
botão em Prazos, negrito herdado pelo conteúdo das abas e conteúdo de abas invisível para o UI Automation
(faltava `PART_SelectedContentHost`), avisos (`Callout`) invisíveis para o Narrador (agora grupo nomeado).

## Revisões independentes
Revisão de privacidade do fluxo web (agente do projeto): 4 achados médios e 5 baixos, todos corrigidos. A área de
transferência agora é limpa ao fechar, ao trocar de foto e em "Apagar tudo". XMP/IPTC/texto de PNG passam a ser avisados.
A confirmação avisa quando a cópia limpa está desligada. As cópias temporárias são apagadas mesmo se a limpeza dos dados
falhar. A exclusão recusa caminhos fora da pasta. A cópia limpa é preparada fora da thread da interface. Os textos dos
buscadores não prometem resultado.

## Foto íntima, dossiê e guia de provas (Etapa 3)
Imagens sintéticas geradas pelo próprio E2E: uma referência texturizada; na pasta, a mesma recomprimida, um recorte
girado, outra imagem e uma imagem lisa. A busca da aba Foto íntima (`ProtectionService.Search`) analisou as 4 imagens da
pasta e achou 2 possíveis cópias (recomprimida e recorte girado). A imagem lisa saiu como "sem informação suficiente", e a
outra imagem não foi marcada.

Toda correspondência exige "É esta foto?" antes de entrar no caso. Uma descartada não entra. O `privora.dat` não muda
antes de "Criar caso" (data de gravação comparada). O dossiê exportado não traz nomes de arquivo, caminhos nem `<img>`.

Amostra mínima, de regressão. Não mede precisão em fotos reais e não indica nada sobre a internet.
## Não verificado (não inventar resultado)
- Upload real nos sites (Google Lens, Bing, TinEye, Yandex): por regra do projeto nenhuma foto foi enviada; só foi
  verificado que as páginas oficiais existem e respondem nos endereços do catálogo (2026-12-12). A experiência de colar
  (Ctrl+V) depende de cada site e não foi testada.
- Instalação/atualização/desinstalação em **Windows limpo** (VM), atalhos, "Aplicativos" e SmartScreen.
- Assinatura de código; compatibilidade bit a bit do PDQ com a referência.
- Narrador/NVDA, alto contraste e escala 125–200% em teste manual (a acessibilidade foi exercitada por UI Automation,
  teclado e Ctrl+1…5). Arrastar e soltar foi implementado mas não automatizado (os testes usam o campo de caminho).
- Robustez medida só em imagens sintéticas; fotos reais podem ter outro comportamento.
- Aba Foto íntima: desfoque sob RDP e na miniatura do Alt+Tab, e alto contraste trocado com o app aberto, sem teste manual.
