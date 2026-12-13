# Privora — MVP multibuscador (especificação e estado)

Data: 2026-12-12. Escopo: localizar cópias de imagens **próprias ou autorizadas**. Prévia portátil em `out/multi`,
gerada por `build.ps1 -Target vision -PreviewDir out\multi`. Fica fora do instalador, como o auxiliar da ADR-0013.

## Especificação recebida (resumo fiel)
- Orçamento R$0 obrigatório. Sem commit, push, instalação, criação de contas, chamadas reais ou uso das credenciais reais
  durante o desenvolvimento e os testes.
- Orquestrador modular no auxiliar C# 5, com adaptadores independentes:
  - Google Cloud Vision (existente);
  - Wikimedia Commons: `allimages` por SHA-1 + `GlobalUsage`, reaproveitando o NetProbe e a política de contato, sem
    inventar contato.
- Um único fluxo de seleção, fontes marcáveis, status por fonte. Envio só com confirmação explícita, que discrimina
  destinos e dados.
- Wikimedia: só para material público autorizado. Não envia a foto nem o nome do arquivo: só o hash exato e, depois, o
  título público. Sem contato configurado, a tela mostra como configurar.
- Proibido publicar fotos privadas ou indexar pessoas.
- Resultados desduplicados por URL, preservando a fonte, página x arquivo, integral x parcial e a evidência.
- Falha parcial não apaga resultados. Sem novas tentativas automáticas. Lista virtual, UI responsiva, limite de tempo e
  falha registrada por fonte.
- Preservar o `VisionBudget` e bloquear o envio se não houver reserva.
- Modo estrito R$0 ligado por padrão: só fontes sem possibilidade de cobrança. O Vision, que exige faturamento, só com
  opção explícita, avisando que o limite local não garante gratuidade.
- O fluxo anterior (Buscar foto própria) continua acessível. Fornecedores não implementados não aparecem como ativos.
- Testes offline: multibusca, fonte única, cota, falhas, privacidade, duplicatas e o TSV real do lote.

## Desenho implementado
Arquivos em `tools/vision-helper/`:
- `MultiSearch.cs`:
  - `ISearchSource`: id, nome, destino, dados enviados, possibilidade de cobrança, disponibilidade e busca;
  - `MultiSearchOrchestrator`: uma thread por fonte, limite de tempo por fonte, nenhuma nova tentativa;
  - `HitMerger`: desduplicação por URL normalizada.
- `VisionSource`: a foto inteira para `vision.googleapis.com`. Chave em `Privora/GoogleVision`; `VisionBudget` reservado
  pelo `Http` antes do envio, e reserva recusada bloqueia o envio.
- `CommonsSource`:
  - envia só o SHA-1 dos bytes para `commons.wikimedia.org` (`list=allimages&aisha1=`);
  - para cada arquivo idêntico, envia o título público ao `prop=globalusage`;
  - exige `PRIVORA_NETPROBE_CONTACT` válido (política de User-Agent da Wikimedia) e a marcação "imagem já pública e
    autorizada".
- Aba "Multibusca":
  - foto, fontes, modo estrito R$0 (padrão) e opção explícita de faturamento do Vision;
  - confirmação única com destinos e dados; status por fonte; lista virtual mesclada.

Estados por fonte: não selecionada, indisponível (com o motivo e como resolver), bloqueada pelo modo estrito, recusada,
cancelada, pesquisada com resultados, pesquisada sem correspondência, cota, falha de rede, erro do fornecedor, limite
local, falha local e tempo esgotado.

## Acréscimos durante a execução
- **Wikipédia PT e EN (opcionais):** acervos locais em hosts fixos (pt.wikipedia.org, en.wikipedia.org), por
  llimages&aisha1 + list=imageusage. São acervos diferentes do Commons, na mesma rede Wikimedia, e só acham cópias
  exatas. Mesma trava de contato e de material público; desmarcados por padrão.
- **Contato editável na aba Multibusca:**
  - validado por Http.IsValidContact e enviado só no User-Agent das consultas Wikimedia (o Google nunca recebe);
  - só é salvo ao clicar em "Salvar contato", cifrado com DPAPI por usuário em %LOCALAPPDATA%\Privora-Local\wikimedia-contato.dat, fora do repositório;
  - "Limpar contato" apaga o arquivo e desativa as fontes Wikimedia;
  - a variável PRIVORA_NETPROBE_CONTACT continua valendo como alternativa;
  - nenhum contato real foi preenchido.
- **Correção de parsing (achada no lote real de 17:37:10):** 13 páginas MediaWiki /wiki/File:X.jpg eram classificadas
  como "arquivo" pela extensão. Agora /wiki/ é sempre página (VisionUrl.Classify).

## Verificação (offline, 2026-12-12)
- Auxiliar: 121/121, todos com transporte simulado por host e contato example.org só nos testes. Cobrem:
  - multibusca com 4 fontes e mescla; fonte única;
  - modo estrito e faturamento; cota; falhas parciais;
  - privacidade (só GET com SHA-1 para a Wikimedia, sem foto nem nome; confirmação recusada = 0 requisições);
  - duplicatas; limite de tempo; sem novas tentativas; VisionBudget;
  - TSV real (705 → endereços únicos, lista virtual < 1,5 s); janela; contato.
- NetProbe: Vision 51/51, lote 35/35, SHA-1 24/24, globalusage 31/31. Nenhuma chamada real.

## Limitações
- O Vision cobre o índice web do Google; não é o Google Lens e não garante cobertura. Exige faturamento ativo no projeto.
- O Commons acha só cópias **byte a byte idênticas** em um único acervo. O GlobalUsage mostra só páginas Wikimedia que
  usam o mesmo arquivo. Nenhum dos dois é busca visual ampla.
- Nenhum resultado prova ausência na internet. Nada sobre cobertura de imagem íntima foi validado.

## Próximos adaptadores (condicionados)
Só entram como fonte ativa se cumprirem as três condições: API oficial permitida, custo R$0 sem cadastro pago e
privacidade aceitável (sem retenção ou com retenção documentada; envio de hash preferível ao da foto).

| Candidato | Situação | Condição para entrar |
|---|---|---|
| TinEye API | Paga; o sandbox devolve resultados fictícios | Plano gratuito oficial ou licença concedida |
| Bing Visual Search | Descontinuado em 2025 | Nova API oficial |
| Yandex Cloud Search API | Teste indisponível para novos clientes | Oferta gratuita sem faturamento |
| StopNCII / Take It Down | Sem API pública de busca; hash em parceria | Acordo formal; hash local, nunca a foto |
| Revendedores do Google Lens (SerpApi etc.) | Raspagem e URL pública da imagem | Excluídos |

Nenhum deles aparece como ativo na interface.
