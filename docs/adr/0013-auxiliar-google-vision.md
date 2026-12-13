# ADR-0013 — Auxiliar separado "Buscar na internet" (Google Cloud Vision)

Data: 2026-12-12. Estado: aceita por autorização expressa do proprietário, em prévia portátil.

## Contexto
O objetivo do MVP é achar páginas com possíveis reproduções da foto do próprio usuário, inclusive íntima. A única via
oficial a custo zero hoje é o Cloud Vision Web Detection (teste gratuito). A ADR-0001 (sem rede no app) e a ADR-0008
(imagem íntima só local) impedem que isso rode dentro do `Privora.exe`.

## Decisão
- O app ganha só um botão, "Buscar na internet", que **abre outro programa** (`Privora.VisionHelper.exe`) por
  `Process.Start`. O código de `src/` continua sem API de rede, e as verificações estática e de binários continuam valendo.
- O auxiliar (WinForms, em `tools/vision-helper/`) reaproveita o `Privora.NetProbe.exe` como biblioteca: `Http`,
  `VisionParse`, `VisionBatch` e `VisionBudget`. É empacotado à parte, numa prévia portátil, e **não** entra no
  instalador.
- A chave fica no Gerenciador de Credenciais do Windows: credencial genérica `Privora/GoogleVision`, gravada por
  `CredWriteW` em UTF-16. A tela só mostra se ela existe, nunca o valor.
- Envio da foto própria só por ação explícita: escolher o arquivo, marcar a autorização e confirmar o diálogo de envio
  ao Google. Nada de casos é enviado automaticamente. A foto e as URLs não são gravadas em disco. (Alterado pela ADR-0014, 2026-12-12: a pedido da pessoa, com confirmação, os endereços podem ir ao app num arquivo cifrado e temporário, até 24 horas; a foto continua nunca gravada.)
- O resultado separa três situações: correspondências encontradas (página e arquivo, clicáveis só se http/https),
  "nenhuma correspondência" e "não foi possível pesquisar", que cobre falta de chave, cota, chave inválida, rede,
  limite local e erro do Google.

## Consequências
- A ADR-0008 passa a ter uma exceção: só no auxiliar, só com consentimento por envio, e o Google recebe a imagem.
  Chamadas síncronas não são persistidas pelo Google (termos do Cloud Vision), mas o risco de terceiro existe e é
  mostrado ao usuário.
- Teto local de 900 tentativas em 32 dias (`VisionBudget`), abaixo das 1.000 unidades grátis por mês.
- Testes do auxiliar são offline: transporte simulado e credencial sintética, nunca a chave real.

## Decisão do proprietário (2026-12-12)
- O auxiliar continua **fora do instalador** na versão 0.3.0 e segue como prévia portátil.
- Quando entrar no instalador, o modelo de chave será **cada pessoa usar a própria chave** (BYOK): a credencial fica no Gerenciador de Credenciais da própria pessoa. Não haverá servidor do operador, nem chave compartilhada, nem custo para o operador.
- O que muda nessa ocasião será analisado na Etapa 7:
  - instalador;
  - atualização e desinstalação;
  - verificações de rede;
  - textos de consentimento;
  - faturamento da pessoa.