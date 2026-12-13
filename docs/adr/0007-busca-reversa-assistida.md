# ADR-0007 — Busca reversa na internet: fluxo assistido no navegador, sem API e sem scraping

Data: 2026-12-12. Estado: aceito.

## Contexto
O proprietário pediu busca reversa na internet de **fotos comuns, não íntimas, próprias ou autorizadas**, com a maior
cobertura possível, incluindo o Google, sem custo adicional, sem upload silencioso e sem scraping. A busca na web
precisava ficar separada da comparação em pastas locais (ADR-0003). Fontes em RESEARCH.md §9.

## Alternativas avaliadas
| Opção | Cobertura | Custo | Conformidade | Decisão |
|---|---|---|---|---|
| Google Cloud Vision, Web Detection | Índice do Google | 1.000 unidades grátis por mês, depois US$ 3,50 por 1.000; exige conta de faturamento | Oficial, mas o app enviaria a foto pela rede e precisaria de chave e cartão | Rejeitada: viola "sem custo" e "nenhuma rede no app" (ADR-0001) |
| Endpoint `lens.google.com/uploadbyurl` | Google Lens | Zero | Não documentado e em remoção (Mozilla bug 2056669); exige URL pública da foto | Rejeitada |
| Bing Visual Search API | Índice do Bing | — | APIs Bing Search aposentadas em 11/08/2025 | Indisponível |
| TinEye API | Índice TinEye | Paga (pacotes) | Oficial | Rejeitada: custo |
| Yandex Search API (imagens) | Índice Yandex | Exige Yandex Cloud; preço não verificado | Oficial; empresa sediada na Rússia | Rejeitada: custo/conta e jurisdição |
| PicImageSearch (MIT) ou SERP pagos | Vários | Zero ou pago | Raspam páginas de consumo; os Termos do Google proíbem acesso automatizado | Rejeitada: scraping |
| **Fluxo assistido no navegador** | Google Lens, Bing, TinEye, Yandex (páginas oficiais) | Zero | A pessoa envia a foto no site oficial, sob os termos do site | **Aceita** |

## Decisão
- O Privora **não envia a foto**. Ele prepara uma cópia, abre a página oficial do buscador no navegador padrão (somente
  URLs HTTPS do catálogo verificado), mostra o arquivo no Explorer e copia a imagem para a área de transferência.
  Quem envia é a pessoa, no site.
- Antes de cada abertura há uma confirmação que diz qual empresa recebe a foto se ela enviar, como enviar e o que o site
  faz com imagens. Os buscadores só ficam habilitados depois de escolher a foto e marcar a declaração de uso
  (foto comum, própria ou autorizada, sem identificar pessoas). A declaração vale por foto.
- Por padrão a cópia enviada é **limpa**: sem GPS, câmera e data, com a orientação aplicada e lado máximo de 4096 px.
  O original nunca é alterado. A cópia fica em `%TEMP%\Privora-busca` e é apagada ao trocar de foto, ao fechar, ao iniciar
  e em "Apagar todos os dados". A imagem copiada é limpa da área de transferência após 120 s, se ainda for do Privora,
  e não entra no histórico nem na nuvem do Windows.
- O app mostra a cobertura ("abriu N de 4") e o aviso de que resultado vazio não prova ausência.
- Links encontrados podem virar um caso em "Meus casos" (tipo "foto comum usada sem autorização").

## Consequências
- Cobertura real depende da pessoa repetir a busca em mais de um site; o Privora não consolida resultados.
- Nenhuma chave, conta, cobrança ou tráfego de rede no app; a verificação estática do build continua valendo.
- Se um buscador mudar de endereço, só o catálogo precisa ser atualizado (campo `VerifiedOn`).
- Não há reconhecimento facial nem busca de pessoas: o fluxo trata só da foto escolhida e a declaração proíbe esse uso.
- Reavaliar se surgir API oficial gratuita e sem faturamento que aceite chamadas do desktop sem expor chave.
