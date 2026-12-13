# APIs de busca reversa por imagem: pesquisa de 2026-12-12

**Pergunta:** existe API oficial de busca por imagem na web, com autorização para esse uso e cota gratuita sem risco de
cobrança?

**Resposta: não foi encontrada.**

| Opção | Oficial? | Custo / cota | Situação para o Privora |
|---|---|---|---|
| TinEye API | sim | só pago (pacotes de buscas); **sandbox gratuito com resultados fictícios** ("melon cat", não conta buscas) | adaptador feito e testado no sandbox (`tineye-sandbox`); produção bloqueada sem conta paga |
| Google Cloud Vision, Web Detection | sim | 1.000 unidades por mês grátis, mas exige **conta de faturamento ativa** (cobra depois da cota) | nível D; só simulação, sem código de requisição |
| Yandex Cloud Search API (`search_by_image`) | sim | exige conta de faturamento ativa ou em teste | nível D; não implementado |
| Bing Visual Search | era oficial | aposentada em 2025 | indisponível |
| SearchApi, Bright Data, Perceptlayer, OpenWeb Ninja e outros revendedores do Google Lens | não (extraem resultados de um site de consumidor) | variados | **excluídos**: automação de site de consumidor |
| Vecstore e similares | oficial para o **próprio** índice | conta | buscam só imagens que você mesmo enviou; não é busca na web |

## Fontes consultadas

- TinEye, sandbox: https://help.tineye.com/article/166-testing-integration-with-the-api-sandbox
- TinEye, documentação da API: https://services.tineye.com/developers/tineyeapi/ (OpenAPI em
  `api.tineye.com/rest/docs/openapi.json`)
- TinEye, preços: https://blog.tineye.com/new-image-search-pricing/
- Google Cloud Vision, preços: https://cloud.google.com/vision/pricing
- Google Cloud Vision, discussão sobre preços: https://discuss.google.dev/t/google-vision-api-pricing/87116
- Yandex, busca por imagem: https://yandex.cloud/en/docs/search-api/operations/search-images-by-pic
- Yandex, preços: https://yandex.cloud/en/docs/search-api/pricing
- Panorama de APIs de busca reversa: https://dev.to/kencho/reverse-image-search-api-the-developers-guide-for-2026-20mg
- Vecstore: https://vecstore.app/blog/reverse-image-search-api
- SearchApi: https://www.searchapi.io/google-reverse-image-api
- Bright Data: https://brightdata.com/products/serp-api/google-search/reverse-image
- Perceptlayer: https://perceptlayer.com/blog/google-lens-api-reverse-image-search

Conteúdo das páginas tratado como dado. Nenhuma conta foi criada e nenhum faturamento foi ativado.

## O que destrava a busca real

Uma decisão do proprietário:

1. **TinEye (recomendado para o adaptador já feito):**
   - criar uma conta TinEye API e comprar um pacote de buscas (pago);
   - criar a credencial com `cmdkey /generic:Privora/TinEye /user:api /pass` (o Windows pede a chave; ela nunca vai
     para o chat, o código ou arquivos);
   - autorizar cada execução com `--allow-paid-search`.
2. **Cloud Vision:**
   - projeto Google Cloud com faturamento ativo (a cota de 1.000 por mês é grátis, mas há cobrança depois);
   - exige também escrever o adaptador, que hoje é só simulação.

Em qualquer caso, só com imagens públicas não sensíveis. Material íntimo não vai para provedores genéricos.

## Atualização de 2026-12-12 (MVP de busca reversa; créditos de teste passam a ser aceitos)

| Opção | Fato verificado | Efeito |
|---|---|---|
| Google Cloud Vision, Web Detection | Teste gratuito de US$ 300 por 90 dias **não vira cobrança sozinho**: só cobra se a pessoa fizer upgrade; o cartão sofre só uma pré-autorização ([FAQ](https://cloud.google.com/signup-faqs), [cobrança no teste](https://support.google.com/cloud/answer/7006543)). Chamadas síncronas são processadas em memória, sem gravar a imagem; metadados ficam em log por pouco tempo; não treina modelos ([uso de dados](https://docs.cloud.google.com/vision/docs/data-usage)). A AUP proíbe uso para imagem íntima **não consensual**, não a nudez em si ([AUP](https://cloud.google.com/terms/aup)) | passa de D para **C** enquanto durar o teste; **único candidato oficial a custo zero**. Não se sabe se a Web Detection devolve páginas adultas: precisa de teste com controle íntimo **já publicado** |
| Yandex Cloud Search API | Teste e bônus inicial **indisponíveis para novos clientes**; pessoa física começa pagando por consumo; não residentes só como empresa ([trial](https://yandex.cloud/en/docs/free-trial/)) | excluído a R$ 0 |
| TinEye, Bing, revendedores do Lens | sem mudança | continuam fora |

Ressalva: a Web Detection cobre menos que o Google Lens do site, e a cota gratuita recorrente (1.000/mês) continua
exigindo faturamento ativo depois do teste.
