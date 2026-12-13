# ADR-0003 — Hash perceptual: porte próprio do PDQ (BSD) + dHash + SHA-256

- Status: aceito (2026-12-11)
- Alternativas: pHash (GPLv3 — incompatível com futura distribuição comercial), imagehash (Python), bibliotecas
  .NET de terceiros (download, manutenção incerta), apenas dHash (menos robusto).
- Decisão: porte em C# do PDQ conforme o código de referência C++ (luminância, filtro Jarosz, decimação 64×64,
  DCT 16×16, mediana, qualidade), com aviso BSD da Meta; dHash 64 bits como reforço para imagens de baixa
  qualidade PDQ; SHA-256 para duplicatas exatas. Limiar padrão PDQ ≤ 31 (README de referência).
- Desvios documentados: imagens maiores que 1024 px no maior lado são reduzidas pelo WIC antes do hash
  (desempenho); orientação EXIF ignorada; canal alfa ignorado (pixels transparentes entram com a cor gravada,
  o que pode aproximar imagens com fundos transparentes diferentes); ordem hexadecimal segue a recordação de `Hash256::format`
  (palavras de 16 bits em ordem decrescente) — **compatibilidade bit a bit com a referência não verificada**
  (vetor de teste exige baixar imagem; o próprio repositório tem dois valores divergentes). Para comparação
  local, a ordem dos bits é irrelevante.
- Consequências: interoperabilidade com bancos de hashes externos só após validação com vetores oficiais.

## Atualização 2026-12-12 (0.2.0)
- **Transformações**: além do hash direto, cada imagem guarda as 8 variantes diedrais do PDQ (rotações de 90° e
  espelhos), calculadas da própria DCT 16×16 (transpor e inverter sinal das frequências ímpares) com mediana própria,
  e as mesmas 8 variantes de recortes centrais de 90% e 80%. Uma comparação com variante só conta até a distância 24
  (`TransformThreshold`), mais rígida que o limiar direto.
- **Pouca informação visual**: qualidade PDQ < 50 (ex.: cor chapada) → só cópias exatas por SHA-256; a imagem é listada
  e explicada.
- **Confiança**: Cópia idêntica (SHA-256), Muito parecida (≤ 15), Parecida (≤ limiar, padrão 31), Possível versão
  alterada (variante ≤ 24), com a transformação detectada.
- Medido em imagens sintéticas: recorte 5% 12/12, rotação 90° 12/12, espelho 12/12; 48 imagens → 12 grupos sem
  mistura; menor distância entre imagens diferentes com variantes 100; imagens chapadas 0 pares falsos.
- Custo: ~26 imagens/s (antes 38). dHash deixou de decidir semelhança (fica só como informação).
