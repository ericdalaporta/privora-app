# Privora: o que existe, o que falta e o que é viável

Data: 2026-12-12 · Versão analisada: 0.2.0 (commit `6bb8a82`) · Documento de trabalho, não é parecer jurídico.

## 1. Resumo

O fluxo pretendido para o produto é este:

1. a vítima envia uma foto dela mesma, inclusive nude ou foto íntima;
2. o sistema encontra **onde** a foto está (site, link) e **quando** foi postada;
3. o sistema gera um **documento jurídico** para entregar a advogados;
4. tudo num **site acessível**, em que a vítima confere se é mesmo ela.

**Hoje o Privora 0.2.0 não faz nenhuma das etapas 1, 2 e 4, e faz a etapa 3 só em parte.** Não é um defeito
escondido: o app foi construído com regras que proíbem exatamente esse fluxo, por pedido anterior do proprietário
("nada de conteúdo íntimo, busca de pessoas por rosto") e por segurança das vítimas. A tela de busca exige marcar:
*"É uma foto comum (não íntima)… Não vou usá-la para descobrir quem é uma pessoa."*

Mudar isso é uma **decisão de produto do proprietário**, com riscos legais sérios (seção 6). Parte do fluxo é
viável já, de forma local e gratuita (seção 7). Outra parte só funciona com parcerias, dinheiro e um operador
responsável pelos dados. E "descobrir quando foi postada" não tem solução confiável em geral.

| Etapa desejada | Hoje | Viável? |
|---|---|---|
| Enviar foto íntima | **Bloqueado de propósito** | Sim, localmente, sem enviar a terceiros |
| Encontrar site e link | **Não faz** (a pessoa busca sozinha em sites gerais e cola os links) | Só com parceria ou monitoramento pago; os buscadores gerais não servem para isso |
| Data da postagem | **Não faz** | Só a data que a página mostrar ou a primeira vez que alguém registrou; prova formal exige ata notarial ou captura certificada |
| Documento para advogado | **Parcial**: relatório HTML/JSON e notificação do art. 21 | Sim, local e sem custo |
| Site acessível | **Não**: é programa para Windows | Sim tecnicamente, mas exige servidor, segurança e responsabilidade pelos dados |
| Vítima conferir se é ela | **Não** | Sim, com prévia borrada e escolha de revelar |

## 2. Como foi testado

- Só dados sintéticos: textos fictícios, domínios `.invalid`, imagens geradas por código. **Nenhuma imagem íntima
  real ou simulada foi usada nem enviada a lugar algum.** Por regra do projeto, o teste do fluxo com imagem íntima é
  feito sobre o comportamento do app, não com conteúdo.
- Suítes automáticas da 0.2.0 (rodadas nesta data): 42/42 unitários, 22/22 de interface, 26/26 de instalador.
- Teste funcional novo: criei um caso sintético do tipo "Imagem íntima divulgada sem consentimento", com 2 links,
  1 pedido, 1 evidência e 1 registro. Gerei o relatório HTML/JSON e os 4 modelos e li o resultado como um advogado leria.

## 3. O que existe hoje

| Função | Situação | Observação |
|---|---|---|
| Casos (Meus casos) | Funciona | Tipo, plataforma, links, descrição, situação, pedidos com protocolo e prazo, linha do tempo, evidências por SHA-256 |
| Prazos | Funciona | Vencidos e próximos, com próximo passo; casos encerrados não alertam |
| Busca na internet | Funciona **para fotos comuns** | Abre Google Lens, Bing, TinEye e Yandex no navegador com cópia sem metadados; **a pessoa envia e lê os resultados no site**; o Privora não recebe resultado |
| Busca nas pastas | Funciona | Acha cópias idênticas, parecidas, giradas, espelhadas e recortadas **neste computador**; não olha a internet |
| Modelos de texto | Funciona | Notificação do Marco Civil art. 21, denúncia em plataforma, acompanhamento, foto comum |
| Relatório do caso | Funciona, com lacunas | HTML (imprimir como PDF) e JSON |
| Canais de ajuda | Funciona | SaferNet, StopNCII, Take It Down, Google (remoção), Ligue 180, Disque 100, Chayn |
| Privacidade | Funciona | Dados cifrados no computador (DPAPI), sem conta, sem nuvem, apagar tudo |
| Instalador | Funciona | Instala, atualiza e desinstala; sem assinatura digital |

## 4. Etapa por etapa

### 4.1 "A pessoa joga uma foto íntima dela"
- **Hoje:** a busca na internet só libera os buscadores depois da declaração de foto **não íntima**. A busca nas
  pastas também pede "fotos comuns". Não existe fluxo para imagem íntima. Para esses casos, o app só encaminha para
  StopNCII (adultos) e Take It Down (conteúdo de quando a pessoa tinha menos de 18 anos).
- **Por que foi bloqueado:** enviar um nude ao Google, à Microsoft, ao TinEye ou ao Yandex entrega o material
  íntimo a terceiros. Isso inclui o Yandex, empresa sediada na Rússia. Além disso, o Privora não teria como impedir
  que alguém envie a foto íntima de **outra pessoa**.
- **O que dá para fazer:** aceitar a imagem íntima **só localmente**, sem upload. Exemplos: comparar com capturas de
  tela que a vítima já salvou, gerar o hash para o StopNCII no próprio aparelho ou mostrar prévia borrada.

### 4.2 "O sistema encontra onde a foto está (site, link)"
- **Hoje:** o Privora não encontra nada sozinho. Ele abre sites de busca gerais; a pessoa procura, copia os links e
  cola no passo 4 para criar o caso.
- **Por que não encontra:**
  - não existe API oficial gratuita de busca reversa que inclua o Google (RESEARCH §9, ADR-0007);
  - os Termos do Google proíbem acesso automatizado;
  - buscadores gerais aplicam filtros de conteúdo explícito, então tendem a **não mostrar** sites adultos (não
    verificado com teste; seria preciso enviar material íntimo, o que o projeto não faz);
  - não há API pública para pesquisar dentro de sites adultos e fóruns.
- **O que seria preciso para encontrar de verdade:** uma de três vias.
  1. **Parceria** com quem já tem índice e acordo com plataformas: StopNCII trabalha com plataformas parceiras, mas
     **não devolve onde a imagem está**, só bloqueia ou remove nelas.
  2. **Serviço pago de monitoramento** que tenha esse índice (ex.: Loti AI, US$ 25/mês segundo o próprio site).
  3. **Construir um rastreador próprio** de sites adultos. Desaconselhado: custo alto, termos de uso, guarda de
     material íntimo de terceiros e risco de encontrar material de menores (seção 6).
- **Busca por rosto** (achar a pessoa em qualquer foto, como o PimEyes) foi rejeitada na pesquisa inicial por risco de
  abuso: perseguição, chantagem e exposição de terceiros. Só seria aceitável com verificação forte de que quem busca é
  a própria pessoa (prova de vida + documento) e com operador responsável.

### 4.3 "Quando foi postada"
- **Hoje:** só existe o campo "Descoberto em" (quando a vítima soube) e as datas dos pedidos.
- **Limite real:** em geral não dá para saber com certeza quando algo foi postado. Fontes possíveis, todas imperfeitas:
  - a data que a própria página mostra;
  - metadados da página;
  - a primeira captura num arquivo da web, quando existir;
  - os registros do provedor. Estes só saem por ordem judicial: o Marco Civil prevê guarda de registros, e os artigos
    exatos estão **a verificar**.
- **Para valer como prova:** captura com data e hora confiáveis (ata notarial em cartório, ou ferramenta de
  preservação de prova digital; nomes e custos **a verificar**) e o SHA-256 do arquivo, que o Privora já calcula.

### 4.4 "Gera um documento jurídico para advogados"
- **Hoje existe:**
  - o relatório do caso (HTML, imprimível em PDF), com tipo, plataforma, datas, links, pedidos, linha do tempo e
    evidências com SHA-256;
  - a notificação extrajudicial do art. 21 do Marco Civil, dirigida à **plataforma**, não ao advogado.
- **Falhas encontradas no teste:**
  1. Título ainda diz "Relatório de **incidente**" (o app agora usa "caso").
  2. JSON pouco legível para terceiros: tipo e situação saem como números (`"Type":0`) e as datas no formato
     `\/Date(1797050400487)\/`.
  3. **Defeito:** evidência sem data do arquivo sai como `-62135589600000` (data mínima do .NET) no JSON.
  4. O relatório não traz as imagens das capturas. Para o caso íntimo isso pode ser desejável, mas não há opção de
     anexar só capturas não íntimas, como a página com o link e a data.
  5. Só cita o art. 21. Faltam a lei penal da divulgação (Código Penal art. 218-C, verificado na pesquisa) e um
     resumo do enquadramento: LGPD (vida sexual é dado sensível) e possíveis outros tipos penais e medidas judiciais
     (**a verificar** por advogado).
  6. Não há seção para o advogado: resumo dos fatos em ordem, o que a vítima quer (remoção, responsabilização,
     indenização), dados de contato, lista de provas, o que ainda falta coletar.
  7. Não há identificação da vítima nem procuração ou autorização para o advogado agir.
  8. Não há geração direta de PDF; depende de "Imprimir → Salvar como PDF" no navegador.
- **Viável já, local e sem custo:** um "**Dossiê para advogado**" em PDF/HTML com tudo isso, sem conteúdo íntimo
  embutido, com aviso de que não é parecer jurídico.

### 4.5 "Site acessível"
- **Hoje:** o Privora é um programa para Windows 10/11. Não há versão web nem de celular. O que existe de
  acessibilidade: teclado completo (Ctrl+1…5), nomes para leitor de tela via UI Automation e foco visível.
  **Narrador, alto contraste e escala 125–200% ainda não foram testados manualmente.**
- **O que um site exigiria:**
  - servidor e contas;
  - guarda de dados sensíveis de vítimas: o operador vira responsável pelo tratamento pela LGPD, com segurança,
    encarregado e resposta a incidentes;
  - custo mensal;
  - conformidade WCAG 2.2 AA.
  Isso contraria a decisão atual de "tudo no computador da pessoa" (ADR-0001/0002). Um vazamento num site desses
  seria gravíssimo.

### 4.6 "A vítima vê se realmente é ela"
- **Hoje:** não há tela de resultados encontrados na internet (o Privora não recebe resultados). A busca nas pastas
  mostra miniaturas **sem borrar**.
- **Viável:** prévia borrada por padrão, com botão "mostrar" e a opção "não sou eu / não é esta foto". Os
  resultados ficam marcados como "confirmado pela pessoa" antes de entrar no dossiê.

## 5. Outras coisas que o app ainda não faz
- Não captura a página (print com link, data e hora); a pessoa precisa fazer à parte e registrar o arquivo.
- Não verifica se um link continua no ar depois do pedido de remoção (o app não usa a internet).
- Não envia pedidos nem denúncias. Por desenho, a pessoa envia pelos canais oficiais.
- Não avisa prazos fora do app (sem notificação do Windows); não tem senha própria nem backup cifrado.
- Catálogo de canais sem os formulários das grandes redes (Meta, TikTok, X, YouTube, Kwai, Telegram); eles não foram
  verificados.
- Sem assinatura digital do instalador, sem teste em Windows limpo, licença indefinida.

## 6. Riscos de fazer como descrito (precisam de resposta antes de construir)
1. **Menores de 18 anos.** Se a imagem for de alguém menor (ou de quando a pessoa era menor), guardar, transmitir ou
   processar o material pode ser crime pelo ECA. O caminho é só Take It Down e SaferNet. O sistema não pode guardar
   esse material.
2. **Foto de outra pessoa.** Sem verificar quem envia, a ferramenta vira instrumento de perseguição e chantagem:
   achar onde está o nude de alguém para espalhar mais.
3. **Guarda de material íntimo.** É dado sensível. Um vazamento repetiria a violência. O desenho mais seguro nunca
   tira a imagem do aparelho e trabalha com hash.
4. **Envio a terceiros.** Mandar o nude a buscadores gerais expõe a vítima a empresas e jurisdições estrangeiras, e
   provavelmente não encontra nada (filtros de conteúdo explícito).
5. **Raspagem de sites** viola termos de uso e pode gerar responsabilidade.
6. **Falsos resultados.** Apontar o site errado num documento jurídico prejudica a vítima. Toda correspondência
   precisa da confirmação dela e de nível de confiança, como o app já mostra na busca nas pastas.
7. **Promessa enganosa.** "Encontra onde sua foto está" não pode ser prometido sem cobertura real. Resultado vazio
   não prova ausência.
8. **Retraumatização.** Mostrar o material sem aviso. Precisa de borrão, aviso e controle da pessoa.

## 7. Caminho recomendado

**Fase A: local, gratuita, possível agora (sem mudar o princípio "nada sai do computador")**
1. Fluxo "imagem íntima" separado e explícito:
   - a foto fica **só no computador**;
   - comparação com capturas que a vítima já tem;
   - encaminhamento guiado para StopNCII (hash no aparelho), remoção de imagens íntimas da Busca do Google e
     Take It Down/SaferNet quando houver menor;
   - aviso claro de que o Privora **não procura em sites adultos**.
2. **Dossiê para advogado** em PDF:
   - fatos em ordem cronológica;
   - links confirmados pela vítima;
   - capturas não íntimas e SHA-256;
   - pedidos e respostas;
   - enquadramento legal revisado por advogado;
   - lista do que falta;
   - sem material íntimo embutido.
3. Guia de preservação de prova: o que capturar (link, data, perfil), ata notarial e cuidados.
4. Prévia borrada e "é você?" em toda imagem mostrada.
5. Corrigir as falhas do relatório da seção 4.4.
6. Teste manual de acessibilidade (Narrador, alto contraste, escala).

**Fase B: precisa de parceria ou orçamento**
- Monitoramento real (índice de sites adultos, busca facial com verificação de identidade) por parceiro especializado,
  ou parceria institucional com SaferNet/StopNCII.
- Revisão jurídica dos modelos e do dossiê.

**Fase C: só com operador responsável**
- Versão web ou celular, contas, servidor; encarregado de dados, avaliação de impacto (RIPD), auditoria de segurança.

## 8. Decisões que dependem do proprietário
1. Mudar o escopo para aceitar imagens íntimas? Se sim, só localmente (recomendado) ou com envio a parceiros?
2. Busca por rosto: aceitar com verificação de identidade forte, ou manter rejeitada?
3. Continuar 100% local (Windows) ou criar serviço web, assumindo responsabilidade e custo pelos dados?
4. Orçamento e parceiros para monitoramento real (Fase B).
5. Advogado(a) para revisar o dossiê e os modelos.

## 9. Limites desta análise
- Nenhum teste com imagem íntima: o comportamento dos buscadores com esse tipo de material **não foi medido**.
- Itens marcados **a verificar** (artigos do Marco Civil sobre registros, outros tipos penais, ferramentas de
  preservação de prova e preços) precisam de fonte primária ou de advogado antes de entrar no produto.
- Preço e alegações de serviços pagos vêm do próprio fornecedor.
