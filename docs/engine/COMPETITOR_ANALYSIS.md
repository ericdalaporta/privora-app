# Concorrentes do Privora: pesquisa pública (acesso em 2026-12-12)

**Escopo e método.** Só li páginas públicas. Não criei contas, não enviei arquivos, não fiz downloads nem entrei em contato com ninguém. Os números são alegações dos próprios fornecedores e ninguém os testou. Em dois casos os sites oficiais responderam HTTP 403 à leitura automática: rulta.com e branditscan.com. Para esses, os dados vêm de trechos das páginas oficiais exibidos pelo buscador e estão indicados como tal.

**Rótulos:**
- **DOC** (VERIFIED_BY_DOCUMENTATION): FAQ, termos, política ou documentação técnica oficial.
- **VENDOR** (CLAIMED_BY_VENDOR): página de marketing ou de preços.
- **INF** (INFERRED): inferência minha, com a justificativa ao lado.
- **UNK** (UNKNOWN): não encontrado.

## Tabela-resumo

| Serviço | Descoberta | Upload de foto/rosto | Reconhecimento facial | Preço (como exibido) | Grátis | Público | API p/ terceiros |
|---|---|---|---|---|---|---|---|
| Adult Model Protection | Busca por nome artístico, monitoramento de sites, DMCA, desindexação (VENDOR) | UNK | Não mencionado (UNK) | $29 a $349/mês (VENDOR) | Sim, limitado (VENDOR) | Criadores adultos, estúdios, figuras públicas | Não mencionada (UNK) |
| Rulta | Username + IA, agentes manuais, DMCA (VENDOR, via buscador) | INF: provável nos planos com face | Sim, nos planos Premier/Legend (DOC, help center via buscador) | $139 a $324/mês + VAT (VENDOR) | Scan grátis, sem remoção (VENDOR) | Criadores OnlyFans/agências | UNK |
| BranditScan | Username, fingerprint de conteúdo, marca d'água, metadados, face, DMCA (VENDOR, via buscador) | INF: provável | Sim, no Premium (VENDOR) | $69 e $149/mês (VENDOR) | Primeiro scan grátis (VENDOR) | Criadores adultos | UNK |
| Ceartas | Crawling com IA, "impressão biométrica", deep web, gestores humanos (VENDOR) | INF: sim (biometria) | Sim, alegado (VENDOR) | $99 a $290/mês; Custom (VENDOR) | Não (VENDOR) | Criadores, influenciadores, marcas | Não mencionada |
| Cam Model Protection | Detecção com IA, agentes manuais, DMCA, Google (VENDOR) | UNK | Não mencionado | $169 a $469/mês (VENDOR) | "Free search", sem detalhes (VENDOR) | Cam models/criadores | Não mencionada |
| DeleteMyLeaks | Google/Brave por handle, sites de vazamento, revisão humana, DMCA (VENDOR) | Não exigido no scan (VENDOR) | Opcional, com consentimento (VENDOR) | $99 a $199/mês (VENDOR) | Scan grátis (VENDOR) | Criadores/agências | Não mencionada |
| Loti AI | Reconhecimento facial na web, remoções automáticas (VENDOR) | Sim: face scan + ID (DOC) | Sim (DOC) | Grátis; planos pagos sob consulta (VENDOR) | Sim, "Everyone" (VENDOR) | Público geral, celebridades | "Coming soon" (VENDOR) |
| StopNCII.org | Hash no dispositivo (PDQ/PhotoDNA; MD5 p/ vídeo), compartilhado com plataformas parceiras (DOC) | Não, a imagem fica no dispositivo (DOC) | Não (INF: só hash) | Não declarado (UNK; INF: gratuito para vítimas) | INF: sim | Vítimas adultas de NCII | Só para plataformas parceiras (DOC) |
| Pixsy | Busca reversa contínua na web, takedowns, cobrança 50% (VENDOR) | Sim, importa/envia imagens (VENDOR) | Não mencionado (INF: casamento de imagem) | $0 a $89/mês (VENDOR) | 500 imagens (VENDOR) | Fotógrafos | Ingestão via API citada; sem documentação pública (VENDOR) |
| TinEye / API / MatchEngine | Fingerprint de imagem contra índice próprio rastreado (DOC) | Sim, enviada ao servidor e apagada logo após a busca (DOC) | Não mencionado (INF: não) | API em pacotes; MatchEngine $200 a $1.500/mês USD (DOC) | Busca web grátis (INF) | Geral, empresas | Sim (DOC) |

## Adult Model Protection

- **O que faz.** Encontra conteúdo vazado, envia notificações de remoção e pede desindexação ao Google, Bing e Yandex. Um humano revisa cada notificação. Remove contas de impersonação e deepfakes (no plano Glamour). VENDOR. https://www.adultmodelprotection.com/
- **Descoberta.** A busca é feita pelo nome artístico. A equipe faz buscas manuais e monitora sites adultos, tubes e redes sociais. VENDOR. Reconhecimento facial e busca reversa não são mencionados: UNK. Mesma URL.
- **Upload e retenção.** UNK.
- **Preço.** Free $0 (um nome, um scan). Starter $29/mês, Essentials $69, Luxe $169, Glamour $349. Studios a partir de $69 por modelo. VENDOR. Mesma URL.
- **Números.** Diz monitorar "centenas" de sites adultos e não publica taxa de sucesso. VENDOR.
- **API.** Não mencionada (UNK).
- **Brasil/PT.** Site só em inglês, sem menção ao Brasil (UNK).

## Rulta

- **O que faz.** Remoções DMCA para criadores de OnlyFans, Fansly e Chaturbate. Também trata vazamentos em redes sociais, perfis falsos e deepfakes. VENDOR. https://www.rulta.com/blog/can-rulta-remove-social-media-leaks-fake-accounts-deepfakes/
- **Descoberta.** O monitoramento é por username. O help center diz que o reconhecimento facial por IA só existe nos planos Premier e Legend. DOC (lido via trecho do buscador; o acesso direto deu 403). https://help.rulta.com/en/category/how-it-works-1p58gt8/
- **Upload e retenção.** INF: o reconhecimento facial exige uma imagem de referência do rosto, mas não encontrei o fluxo nem a política de retenção (UNK).
- **Preço.** Pro $139/mês (1 username), Premier $184 (2), Legend $324 (4), todos + VAT. Há um scan grátis sem remoção. VENDOR. https://www.rulta.com/pricing/
  - Um artigo de ajuda mais antigo cita $109 e $144. Isso indica que os preços mudaram. INF. https://help.rulta.com/en/article/whats-your-pricing-how-it-works-how-much-does-it-cost-stw4fc/
- **API e Brasil.** UNK.

## BranditScan

- **O que faz.** Serviço DMCA para criadores, com desindexação no Google e remoções em redes sociais. VENDOR (via buscador; 403 no acesso direto). https://branditscan.com/onlyfans-dmca
- **Descoberta.** Reconhecimento facial, fingerprint de conteúdo, detecção de marca d'água, correspondência de username e análise de metadados. Scans a cada hora no Premium. VENDOR. https://branditscan.com/explore-benefits
- **Preço.** Premium $69/mês ($690/ano), White Glove $149/mês ($1.490/ano). Primeiro scan grátis, sem cartão. VENDOR. https://branditscan.com/pricing
- **Números.** 98,7% de detecção, mais de 72.000 sites monitorados e "380 milhões de takedowns". VENDOR. https://branditscan.com/branditscan-story
- **Retenção, API e Brasil.** UNK. O Trustpilot tem página em português, mas isso não prova suporte ao idioma (INF).

## Ceartas

- **O que faz.** Detecta e remove vazamentos, deepfakes, impersonadores e reuploads. VENDOR. https://ceartas.io/
- **Descoberta.** Crawling com IA, uma "impressão biométrica" da identidade do usuário (rosto/voz), varredura de Reddit, Telegram e tubes, e gestores de conta humanos. VENDOR. Mesma URL.
- **Upload.** INF: a impressão biométrica pressupõe coleta de dados faciais. A página não explica como (UNK).
- **Preço.** Star $99/mês, Elite $179, VIP $3.490/ano, Custom sob consulta. Busca reversa só a partir do Elite. Sem plano grátis. VENDOR. https://ceartas.io/pricing
- **Números.** "75M+ fontes", "2,5B+ remoções", "12k+ parcerias com plataformas". VENDOR. https://ceartas.io/
- **API e Brasil.** Não mencionados.

## Cam Model Protection

- **O que faz.** Remoções DMCA em plataformas, hosts e no Google. Cobre Telegram, deepfakes e perfis falsos. VENDOR. https://www.cammodelprotection.com/
- **Descoberta.** "Localização com IA" e horas semanais de busca manual por agentes. VENDOR. Reconhecimento facial não é mencionado.
- **Preço.** Pro $169/mês, Superstar $269, Superstar VIP $469. Desconto de até 30% no plano anual. Há um link de "Free Search" sem detalhes. VENDOR.
- **Números.** 99% de sucesso na remoção e cerca de 30 milhões de itens removidos por ano. VENDOR.
- **Retenção, API e Brasil.** Não mencionados. A empresa fica na Holanda (VENDOR).

## DeleteMyLeaks

- **O que faz.** Remoções DMCA com supervisão humana. VENDOR. https://deletemyleaks.com/
- **Descoberta.** Busca o handle no Google e no Brave e consulta sites de vazamento conhecidos. Um humano confirma a maioria dos achados. VENDOR. Mesma URL.
- **Upload.** O scan pede só handle e e-mail. O FAQ diz que a correspondência facial é opcional e depende de consentimento. VENDOR. Mesma URL.
- **Preço.** Essential $99/mês, Advanced $149, Nuke My Leaks $199. Cerca de 20% a menos no plano anual. Scan grátis. VENDOR. https://deletemyleaks.com/pricing
- **Números.** Não promete prazo de remoção (VENDOR).
- **Retenção, API e Brasil.** UNK.

## Loti AI

- **O que faz.** Plataforma de proteção de semelhança (likeness). Detecta e remove conteúdo não autorizado. VENDOR. https://lotiai.com/
- **Descoberta.** Reconhecimento facial, inclusive parcial, em toda a internet, com monitoramento automático 24/7. VENDOR.
- **Upload e retenção.** DOC, segundo a política biométrica (https://lotiai.com/biometric-privacy-policy):
  - Coleta um face scan e assinaturas faciais. Compara uma foto de documento de identidade com o rosto e diz não guardar a foto do documento.
  - Os dados são processados e armazenados na AWS.
  - A exclusão ocorre ao fim do propósito, na revogação do consentimento ou 3 anos após a última interação. É concluída em até 30 dias, e os backups expiram em 35 dias.
  - A política diz que os dados não são vendidos sem consentimento.
- **Preço.** Plano grátis "Everyone". Planos para figuras públicas sob consulta. VENDOR. https://lotiai.com/
- **Números.** Diz usar "dezenas de milhares de servidores". VENDOR.
- **API.** API para desenvolvedores marcada como "Coming Soon" (VENDOR).
- **Brasil.** Não mencionado.

## StopNCII.org

- **O que faz.** A vítima gera hashes das próprias imagens íntimas no dispositivo. As plataformas parceiras recebem os hashes, comparam com o conteúdo publicado e aplicam as próprias políticas. DOC. https://stopncii.org/how-it-works/ e https://stopncii.org/faq/
- **Algoritmos.** PDQ ou PhotoDNA para fotos e MD5 para vídeos. DOC. https://stopncii.org/faq/
- **Local x servidor.** A imagem não sai do dispositivo; só o hash é enviado. DOC. Mesmas URLs.
- **Retenção.** DOC (https://stopncii.org/faq/):
  - E-mail opcional, guardado por 3 dias.
  - Logs de IP por até 30 dias, sem vínculo com o caso.
  - Retirar o caso apaga o caso inteiro.
  - O prazo de guarda dos hashes não é informado (UNK).
- **Elegibilidade.** Maiores de 18 anos nas imagens; menores são encaminhados ao Take It Down. Cobre deepfakes do próprio usuário. Não cobre mensageiros criptografados. DOC. https://stopncii.org/faq/
- **Cobertura.** 23 parceiros listados, entre eles Facebook, Instagram, TikTok, Reddit, OnlyFans, Pornhub, Microsoft/Bing, X, xVideos e xHamster. DOC. https://stopncii.org/partners/industry-partners/
- **Preço.** Não declarado (UNK). INF: serviço sem fins lucrativos e gratuito para vítimas.
- **API.** Existe integração para plataformas, mas não é uma API pública para apps de vítimas. DOC. https://stopncii.org/partners/platform-integration/
- **Brasil.** Interface e FAQ em pt-BR (DOC). A SaferNet Brasil é parceira no país (VENDOR, divulgação da Meta). https://about.fb.com/br/news/2021/12/fortalecendo-nossos-esforcos-contra-a-divulgacao-de-imagens-intimas-nao-consensuais/

## Pixsy

- **O que faz.** Monitora imagens na web com busca reversa 24/7, envia takedowns e cobra licenças retroativas. VENDOR. https://www.pixsy.com/pricing
- **Upload.** O usuário importa ou envia as imagens, por exemplo via Flickr, SmugMug, FTP, S3 ou "API". VENDOR. https://www.pixsy.com/monitor/integrations
- **Reconhecimento facial.** Não mencionado. INF: o produto casa imagens idênticas ou derivadas, não pessoas.
- **Preço.** Free $0 (500 imagens), Personal $19/mês, Advanced $39, Pro $89. Na recuperação de valores, a taxa é de 50% sobre o que for recuperado, sem custo se nada for recuperado. VENDOR. https://www.pixsy.com/pricing
- **Números.** Takedowns válidos em mais de 35 países, em 14 idiomas, e 30 escritórios parceiros. VENDOR.
- **API.** Não encontrei documentação pública (UNK).
- **Brasil.** Não mencionado.

## TinEye, TinEye API e MatchEngine

- **O que faz.** Busca reversa por reconhecimento de imagem, sem palavras-chave nem metadados. Encontra cópias recortadas, editadas e redimensionadas, mas não imagens apenas parecidas. DOC. https://help.tineye.com/article/233-how-does-tineye-work
- **Local x servidor.** O processamento é no servidor. A imagem enviada é apagada logo após a busca e nunca entra no índice. DOC. https://help.tineye.com/article/244-does-tineye-keep-images-i-upload-during-a-search
- **Índice.** "Bilhões" de imagens rastreadas (DOC, mesma URL). Uma fonte terceira cita mais de 18 bilhões (INF, sem data).
- **Reconhecimento facial.** Não mencionado (UNK). INF: o fingerprint é de imagem, não de rosto.
- **API.** Pacotes de 5.000, 10.000, 50.000 e 1.000.000 buscas, válidos por 2 anos. DOC. https://help.tineye.com/article/169-purchasing-search-bundles
  - Exemplo oficial: 5.000 buscas por $200 (DOC, help de auto top-up).
- **MatchEngine.** Busca na coleção do próprio cliente. DOC. https://help.tineye.com/article/211-matchengine-pricing
  - Starter: 5.000 imagens, $200/mês.
  - Basic: 50.000 imagens, $500/mês.
  - Corporate: 500.000 imagens, $1.500/mês.
  - Enterprise: sob consulta.
  - Não achei informação sobre hospedagem nem armazenamento (UNK). INF: exige enviar a coleção ao servidor, o que é incompatível com imagens íntimas.
- **Brasil.** UNK.

## Implicações para o Privora

**Onde um motor local se diferencia** (hash exato + PDQ + verificação geométrica SIFT, sem upload, sem reconhecimento facial, sem takedown automático):

1. **Privacidade.** Quase todos os concorrentes comerciais exigem conta e processamento no servidor. Vários usam biometria facial: Loti (face + documento, AWS, retenção de até 3 anos), Rulta, BranditScan e Ceartas. O Privora não tira nada da máquina. O mais próximo dele é o StopNCII, que também gera hash localmente, mas envia esse hash a terceiros. INF.
2. **Sem biometria.** Comparar imagens, e não rostos, evita os riscos de usar a ferramenta para vigiar terceiros. Também evita o tratamento de dados biométricos, que são dado sensível na LGPD. INF.
3. **Custo e público.** Os concorrentes cobram de $69 a $469 por mês e miram criadores de conteúdo pagos. Vítimas comuns de NCII, que não são criadoras, ficam mal atendidas. Só o StopNCII e os planos grátis limitados as atendem. INF.
4. **Mesma família técnica do StopNCII.** O PDQ é o algoritmo usado pelo StopNCII (DOC). Isso dá ao Privora uma base reconhecida e permite indicar o StopNCII como próximo passo natural. INF.
5. **Robustez com explicação.** O SIFT confirma recortes e edições de forma verificável, o que ajuda a preparar evidências. O TinEye também detecta recortes, mas no servidor. INF.
6. **Idioma.** Nenhum concorrente comercial mostrou suporte a pt-BR. Só o StopNCII tem, com a SaferNet como parceira. INF.

**Onde o Privora é mais fraco:**

1. **Sem crawler nem índice da web.** O Privora só compara arquivos que o usuário já tem ou baixou manualmente. Não descobre cópias sozinho. Os concorrentes alegam de milhares a milhões de sites monitorados, e o TinEye tem bilhões de imagens indexadas. INF.
2. **Sem serviço de remoção.** Não envia DMCA, não pede desindexação e não negocia com plataformas. Concorrentes alegam taxas de remoção de 99% e equipes humanas (VENDOR). O Privora só prepara evidências e orienta. INF.
3. **Sem monitoramento contínuo.** Cada busca é pontual e manual. A busca reversa assistida no navegador depende de o usuário enviar a imagem a buscadores de terceiros, por decisão própria. INF.
4. **Vídeos e deepfakes.** Concorrentes alegam detectar deepfakes por semelhança facial. Hash de imagem não reconhece conteúdo sintético novo com o rosto da vítima. INF.

**Recomendação (INF):** posicionar o Privora como um complemento local e gratuito. Ele organiza evidências e confirma correspondências, e encaminha para o StopNCII, para a SaferNet e para os canais de denúncia das próprias plataformas. Não deve se apresentar como substituto de crawlers comerciais.
