# Limitações conhecidas do motor visual (privora-engine/1)

## Cobertura
- **O motor não procura na internet.** Ele compara arquivos que a pessoa já tem: suas fotos e uma pasta escolhida.
  - A busca real por hash exato (Wikimedia Commons), por texto (Openverse) e a busca visual em catálogo limitado só
    existem na ferramenta isolada `tools/netprobe` (ADR-0011), fora do app.
  - A busca reversa visual na internet não está disponível: o adaptador TinEye só foi testado no sandbox oficial, que
    devolve resultados fictícios. O Cloud Vision funciona só no auxiliar separado (ADR-0013), exige faturamento e
    foi testado apenas com fotos públicas comuns.
  - A descoberta na web continua manual e assistida (ADR-0007).
  - Uma pasta ou um catálogo sem resultado não prova que a imagem não existe em outro lugar.
- **Não reconhece pessoas.** Duas fotos diferentes da mesma pessoa não são cópia, de propósito: não há reconhecimento
  facial (diretiva e ADR-0008). Fotos da mesma sessão também são, em geral, rejeitadas (conjunto M).
- **Deepfakes e montagens novas** não são cópia de arquivo. Só são achados se reaproveitarem uma região grande da foto
  original (fundo, corpo), e mesmo assim como `POSSIBLE_PARTIAL_COPY`.
- **Vídeo**: não suportado. Uma saída é extrair quadros manualmente e comparar como imagens.

## Técnicas
- **Imagens lisas ou chapadas** (céu, gradiente, ilustração em cores sólidas, foto noturna quase preta) geram poucos
  pontos SIFT.
  - Formas planas repetidas têm cantos parecidos, que o teste da razão descarta. Nesses casos valem só SHA e PDQ.
  - O modo adaptativo ajuda pouco. Os testes unitários usam imagens com textura por isso.
  - No catálogo limitado, as 3 abstenções foram desse tipo.
- **Espelho + rotação livre + recorte forte combinados** dependem só do SIFT (o PDQ não cobre). Com menos de 12 pontos
  coerentes, a cópia é perdida.
- **Mudanças fotométricas fortes** (inversão, filtros artísticos, preto e branco com curva não linear) podem reprovar a
  verificação por blocos, mesmo com geometria certa.
  - A verificação exige NCC ≥ 0,6 em pelo menos 50% dos blocos com textura.
  - No modo rigoroso opcional (70%, ADR-0012), também reprovam as cópias com tarja grande: no v2, a tarja de 35%
    caiu de 31/35 para 0/35.
- **Perspectiva** (foto de tela tirada com celular, inclinada): o modelo é de similaridade, sem homografia. Inclinações
  fortes perdem inliers.
- **Formatos**: só os decodificadores WIC instalados.
  - Nesta máquina JPEG, PNG, BMP, GIF, TIFF e JPEG XR passaram no teste real.
  - WebP, HEIC e AVIF **não foram verificados**: não havia amostra, e os codecs da Store não aparecem no registro HKLM.
  - JPEG XL tem decodificador registrado, mas não foi testado.
- **PDQ**: compatibilidade bit a bit com a implementação de referência da Meta ainda não verificada (ADR-0003). Até lá
  não há interoperabilidade com bancos externos de hashes.
- **SIFT próprio**: paridade numérica com o OpenCV não verificada.

## Quadros vizinhos, fundos repetidos e conteúdo compartilhado
- **O motor mede reaproveitamento de pixels, não identidade de captura.**
  - Dois quadros seguidos de um vídeo real (basketball1/2 e rubberwhale1/2) são declarados cópia: 23 deles como
    `HIGH_CONFIDENCE_COPY`, pelo PDQ.
  - O relatório não pode afirmar "é este arquivo" quando o vídeo de origem tem quadros vizinhos.
- **Imagens com a mesma base e elementos diferentes por cima** (fundo repetido) compartilham a maior parte dos pixels.
  - No ensaio anterior são 133 FP pela definição antiga de verdade. O modo rigoroso opcional os reduz a 4, mas perde as
    cópias com tarja grande: em pixels, tarja e objeto novo sobre o mesmo fundo são a mesma operação.
  - Em cenas inéditas criadas para confundir (cerca de 65% dos pixels iguais), as 30 versões com o mesmo fundo e os
    30 quadros vizinhos aparecem como **candidato para revisão**, nunca como alta confiança.
  - Em fotos reais do catálogo, outra tomada do mesmo objeto pelo mesmo fotógrafo gerou 1 alerta na faixa de revisão.
  - O app mostra esses casos como "pode ser uma cópia, confira", e não como certeza.
- **Meta não alcançada nos 18.376 pares antigos (≥ 503 acertos com ≤ 31 FP):**
  - o padrão tem 561 acertos e 173 FP, dos quais 23 na faixa alta;
  - o melhor compromisso é o modo rigoroso, com 559 acertos e 38 FP;
  - os FP acima da meta são quadros vizinhos quase idênticos.
- **Logotipo compartilhado** não gerou falso positivo em cenas inéditas (0 de 10). A amostra é pequena.
- Imagem sem pontos distintivos (img105: PDQ com qualidade 0 e 0 pontos SIFT) só é reconhecida por SHA de bytes ou
  pixels. As demais variações saem `INSUFFICIENT_INFORMATION`, nunca `REJECTED`.

## Desempenho
- O modo profundo custa cerca de 0,1–0,4 s de extração por imagem (o dobro na consulta, por causa do espelho) e cerca
  de 10–30 ms por par. Em pastas grandes contra muitas referências, fica lento. Ver latências em BENCHMARK_RESULTS.
- Falta um índice de descritores (vocabulário visual ou ANN) para comparar com 100 mil ou mais referências no modo
  profundo. O índice PDQ escala até 1 milhão, mas só cobre o que o PDQ alcança.
- O catálogo limitado compara cada consulta com todo o índice: 2,8 s por consulta (p50) contra 47 imagens grandes.
- O benchmark mede latência de parede com 7 threads em paralelo. Uma comparação isolada é mais rápida.

## Validação
- O benchmark usa papéis de parede do Windows, cenas procedurais e, no catálogo limitado, fotos públicas de objetos e
  paisagens, **sem fotos de pessoas**. A textura de pele e de fundos domésticos pode mudar os números.
- A recompressão de redes sociais (outros codificadores, nitidez, crominância) não foi simulada.
- O app usa o motor profundo só na busca com foto de referência ("Nas minhas pastas" → "Análise detalhada").
  - A busca por grupos, sem referência, continua com PDQ: comparar todos os pares com SIFT custaria minutos em pastas
    médias.
  - O custo medido é de cerca de 1 s por foto da pasta, em paralelo.
