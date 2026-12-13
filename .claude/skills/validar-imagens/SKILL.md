---
name: validar-imagens
description: Use ao comparar ou validar processamento e similaridade de imagens locais autorizadas.
---

1. Gere em pasta de testes um conjunto determinístico de imagens sintéticas não íntimas. Registre semente, versões, número de originais e variações. Inclua cópia exata, compressão, redimensionamento, rotação, recorte, padrões parecidos de origens diferentes e imagens de baixa informação. Não use arquivos pessoais, rede ou dados de incidentes.

2. Separe calibração e avaliação por imagem de origem. Compare igualdade byte a byte ou hash criptográfico com os candidatos perceptuais. Calibre limiar só no conjunto de calibração. Compare pelos mesmos pares. Reporte acertos e erros brutos, precisão, revocação, taxa de falsos positivos, tempo mediano, p95 e memória. Marque denominadores vazios como indefinidos.

3. Teste entrada inválida, cancelamento, reabertura e exclusão de índices e miniaturas. Confira que artefatos e logs não expõem dados de entrada. Registre limites da amostra e o procedimento reproduzível em TEST_REPORT.md. Exija confirmação humana para correspondências aproximadas. Nenhum resultado local implica monitoramento da internet.

4. Referência opcional para comparação https://github.com/meta/ThreatExchange — não presume acesso ao serviço.
