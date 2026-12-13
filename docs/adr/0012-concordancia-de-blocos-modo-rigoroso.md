# ADR-0012: concordância de blocos 0,70 como modo rigoroso opcional

- **Status:** aceito em 2026-12-12. O padrão continua 0,50 (`privora-engine/1`); 0,70 fica disponível como opção.
- **Contexto:** nos 18.376 pares do ensaio anterior, o motor tinha 561 acertos e 173 FP, contra 503/31 da referência
  SIFTplus. A análise das saídas brutas mostrou que:
  - 133 dos FP eram "irmãs" com o mesmo fundo (corpus i xor 1) e 36 eram quadros vizinhos de vídeo;
  - os FP passavam pela verificação por blocos com concordância baixa (mediana de 0,58), enquanto os acertos tinham
    mediana de 1,0 (p10 de 0,77).
- **Alternativas** medidas só nos pares antigos, a base de desenvolvimento:

  | Limiar | Acertos | FP |
  |---|---|---|
  | 0,50 (padrão) | 561 | 173 |
  | 0,60 | 560 | 67 |
  | 0,65 | 560 | 45 |
  | **0,70** | **559** | **38** |
  | 0,72 | 557 | 36 |
  | 0,75 | 547 | 35 |
  | 0,80 | 513 | 34 |

  - Nenhum limiar chega a 31 FP: os 22 FP restantes da faixa alta são quadros vizinhos quase idênticos, marcados pelo
    PDQ.
  - Mover tudo para "inconclusivo" esconderia erros; foi descartado.
- **Validação:**
  1. **Cenas inéditas v3** (pré-registro em
     `docs/engine/results/precisao-validacao-v3-inedito/v3-preregistro.txt`, uma execução):
     - 0,70 obteve 330/330 com 58 FP; 0,50 obteve 330/330 com 60 FP;
     - a regra pré-registrada foi cumprida.
  2. **Regressão no teste v2** (mesmo comando da primeira avaliação, 1.287 consultas):
     - 0,70 obteve **1.022/1.102** (eram 1.055), com 0 FP nos dois casos;
     - as 33 perdas são todas de tarja: **tarja de 35% caiu de 31/35 para 0/35** e tarja de 18% de 34/35 para 32/35;
     - nenhuma perda virou "não é cópia": todas foram para "não dá para decidir".
  3. **Catálogo limitado** (fotos reais licenciadas): 91/94 nos dois limiares. Falsos alertas em 30 ausentes: 1 com
     0,50 (outra tomada do mesmo bule, mesmo fotógrafo, na faixa de revisão) e 0 com 0,70.
- **Por que não virou padrão:**
  - Uma tarja chapada sobre a foto original e um objeto chapado diferente desenhado sobre o mesmo fundo são, em pixels,
    a mesma operação. O limiar que corta as irmãs de fundo repetido também corta as cópias com tarja grande.
  - Para vítimas, a cópia com tarja é um caso central. O v3 só tinha tarja de 20%, que sobrevive, e por isso a regra
    pré-registrada não capturou o custo.
  - Pela orientação do proprietário ("mantenha mudanças arriscadas opcionais"), o padrão ficou como estava. É um desvio
    do pré-registro no sentido conservador, sem ajuste de parâmetro no teste.
- **Decisão:**
  - `VerifyOptions.MinBlockAgreement` continua 0,50;
  - `VerifyOptions.StrictBlockAgreement = 0,70` fica disponível no benchmark (`bench pairs --block-agreement 0.7`) e no
    catálogo (`catalog-query --block-agreement 0.7`);
  - o app não ganhou opção na tela (sem redesenho).
- **Consequências:**
  - (+) O app não perde cópias com tarja; a faixa alta fica igual nos dois modos.
  - (+) Quem precisa de menos alarmes na revisão tem um modo medido: nos pares antigos são 559 acertos e 38 FP, com a
    faixa de revisão passando de 52% para 91% de precisão.
  - (−) No padrão, a faixa de revisão continua com muitos FP de fundo repetido e quadro vizinho (150 nos pares
    antigos). O app os mostra como "pode ser uma cópia, confira", nunca como certeza.
  - (−) A meta de ≥ 503 acertos com ≤ 31 FP não foi alcançada em nenhum modo.
- **Caminho futuro:** separar tarja de conteúdo novo exige um sinal que não seja de pixels, como a forma da região que
  não confere (retângulo único versus vários objetos). Isso precisa de um conjunto de desenvolvimento novo e de uma
  validação inédita própria.
