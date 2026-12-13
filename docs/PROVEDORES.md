# Privora | Fontes de busca e regras de custo

Revisão documental em 12/12/2026. Consulte MULTIBUSCA.md para a implementação. Esta lista inclui candidatos sem conta, sem credencial e sem teste de rede. Só o Vision já tinha prova de busca web antes desta etapa.

## O que consultar

| Fonte ou serviço | O que acrescenta | Limite documentado e decisão |
|---|---|---|
| [Wikimedia Commons](https://www.mediawiki.org/wiki/API:Allimages) e [GlobalUsage](https://www.mediawiki.org/wiki/API:Globalusage) | Localizar arquivo idêntico por SHA-1 e as páginas que o usam | Sem cobrança por consulta. Só para arquivos públicos autorizados. Um arquivo recomprimido muda de hash. |
| [Wikipédias locais](https://www.mediawiki.org/wiki/API:Imageusage) | Verificar arquivos locais e procurar páginas que os incorporam | Mesma rede. Respeitar contato, limites e pausas compartilhadas. Não somar como índices web independentes. |
| [Google Cloud Vision](https://cloud.google.com/vision/pricing) | Web Detection com arquivo local, páginas e arquivos completos ou parciais | 1.000 unidades mensais gratuitas. Depois, US$ 3,50 por mil na faixa seguinte. Exclusão do modo estrito enquanto houver faturamento possível. |
| [Bright Data Lens](https://brightdata.com/products/serp-api/google-search/lens) | Resultados do Lens para URL pública | Anuncia 5.000 registros/mês sem cartão. Conferir unidade de consumo, elegibilidade, termos e bloqueio no fim da franquia antes de ativar. |
| [Bing via SerpApi](https://serpapi.com/bing-reverse-image-api) | Outro índice, com URL pública | [250 buscas/mês no Free](https://serpapi.com/pricing) compartilhadas com os demais motores da conta. Exigir plano gratuito sem renovação ou recarga paga. |
| [Lens via SerpApi](https://serpapi.com/google-lens-api) | Alternativa de acesso ao Lens | Mesmo saldo. A [Image API](https://serpapi.com/image-api) aceita até 500 KB. O ID expira em 10 minutos, o que não comprova eliminação do arquivo. Não ativar upload privado. |
| [Yandex via SearchApi](https://www.searchapi.io/docs/yandex-reverse-image-api) | Outro índice para URL pública | [100 consultas iniciais](https://www.searchapi.io/pricing) compartilhadas, sem presumir renovação mensal. |
| [Lens via SearchApi](https://www.searchapi.io/docs/google-lens) | Alternativa de acesso ao Lens | Mesmo saldo. Validar redirecionamentos antes de marcar uma página como origem. |
| [Zenserp](https://zenserp.com/google-image-reverse-search-api/) | Busca reversa Google por URL | Anuncia 50 buscas/mês. Confirmar acesso à operação no plano grátis. |
| [DataForSEO](https://docs.dataforseo.com/v3/serp-google-search_by_image-overview/) | Outro intermediário Google | Sem garantia verificada de custo zero em produção. Desligado. |
| [Pixsy](https://www.pixsy.com/pricing) | Monitoramento de até 500 imagens no plano gratuito | Não equivale a 500 consultas de API. Sem integração automática comprovada. |
| [TinEye](https://help.tineye.com/article/169-purchasing-search-bundles) e [Copyseeker](https://copyseeker.net/how-to/how-searches-are-counted) | Busca de cópias | Não contar pesquisas gratuitas de interface como saldo comercial de API. Exigir contrato de API sem cobrança. |

## Contrato para programar a segunda etapa

1. Separar índice, intermediário e conta de cobrança. Roteamento por índice com no máximo um intermediário por execução. Priorizar nova cobertura sobre repetição. Nunca enviar uma imagem a um fornecedor alternativo sem informar o destino e receber autorização.
2. Para URL pública, exigir escolha explícita de material já publicado. Recusar links privados, assinados ou com credenciais. Nunca hospedar a foto para criar uma URL. Não reutilizar resultados de outro motor como entrada automática. Não usar nomes, perfis ou identificação facial.
3. Em modo estrito, negar por padrão. Admitir apenas serviço sem preço ou conta com bloqueio verificável no fornecedor e sem cartão, recarga ou conversão automática. Franquia desconhecida, vencida, contador ilegível ou custo máximo desconhecido bloqueiam a consulta. Nenhuma ativação por simples presença de chave.
4. Reservar unidades por conta, com exclusão entre processos antes do envio. Contabilizar paginação, resolução de links, upload e novas tentativas. Não devolver saldo após timeout. Respeitar Retry-After sem repetição automática. Saldo inicial de teste não renova. Aplicar o menor saldo entre o provedor e o controle local.
5. Guardar chaves por provedor no cofre do Windows. O pacote do cliente nunca recebe a chave do operador. Se houver diversos computadores, exigir contador central e autenticação antes de distribuir. O limite local de 900 em 32 dias só protege a instalação que o utiliza. [Alertas do Google](https://docs.cloud.google.com/billing/docs/how-to/budgets) não cortam o consumo.
6. Manter URL original e chave de deduplicação separadas. Normalizar apenas esquema, host, porta padrão e fragmento. Preservar caminho, parâmetros que identificam conteúdo, todas as fontes e evidências. Mostrar similaridade separada. Uma URL é uma pista, não prova de publicação indevida.
7. Avaliar cada fonte com controles públicos. Medir páginas únicas novas, imagens com página, arquivos diretos sem página, negativos, latência e consumo. Conferir amostras de páginas. Para material íntimo próprio autorizado, exigir política de conteúdo e retenção verificada por fornecedor. A prova pública não valida essa categoria.

## Critério de liberação

Testar sem chave, chave inválida, esgotamento simultâneo, HTTP 429, resposta parcial, queda de rede, URL repetida e cancelamento. Conferir que o modo estrito faz zero chamadas a fornecedores faturáveis, inclusive em erros. Uma API intermediária documentada não comprova autorização do motor subjacente. Revisar os termos de uso comercial antes de habilitar.
