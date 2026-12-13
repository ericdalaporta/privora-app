# ADR-0008 — Imagem íntima: fluxo próprio, somente no computador

Data: 2026-12-12. Estado: aceito (decisão do proprietário: "Sim, comece a Fase A").

## Contexto
O objetivo do produto passou a incluir vítimas de divulgação de imagem íntima. Elas devem poder usar a própria foto
íntima no Privora, conferir se as cópias são mesmo delas e levar o caso a um advogado.
Até a 0.2.0, o app proibia imagens íntimas em qualquer função. A análise em `docs/ANALISE-PRODUTO-E-LACUNAS.md`
mostrou o seguinte:
- enviar o material a buscadores gerais expõe a vítima a empresas e jurisdições estrangeiras;
- buscadores gerais provavelmente não mostram sites adultos;
- não há API autorizada para procurar em sites adultos;
- guardar ou transmitir imagens de menores de 18 anos pode ser crime (ECA).

## Alternativas
| Opção | Encontra na internet? | Risco | Decisão |
|---|---|---|---|
| Enviar a foto íntima aos buscadores (fluxo da 0.2.0) | Pouco provável (filtros de conteúdo explícito) | Material íntimo entregue a terceiros; nenhum controle de quem envia | Rejeitada |
| Rastreador ou índice próprio de sites adultos | Talvez | Custo, termos de uso, guarda de material íntimo de terceiros, risco de CSAM | Rejeitada |
| Serviço pago de monitoramento | Talvez | Custo; envio a terceiro | Adiada (Fase B, depende de orçamento e parceria) |
| **Fluxo local + encaminhamento oficial** | Não; procura só no computador | Baixo: a foto nunca sai do computador | **Aceita** |

## Decisão
- Nova aba **"Foto íntima"** em Buscar por imagem, separada da busca na internet.
- **Primeira pergunta: idade na foto.** "Menos de 18" ou "não tenho certeza" bloqueia o fluxo: o app não abre a
  imagem e mostra só Take It Down, SaferNet Denúncia e o Canal de Ajuda.
- Para adultos, a foto escolhida fica **só no computador**:
  - prévia **borrada por padrão**, com botão para mostrar;
  - procura de cópias da mesma foto em uma pasta escolhida (PDQ local, ADR-0003);
  - cada resultado só entra no caso depois que a pessoa responde **"é esta foto"**;
  - encaminhamento ao StopNCII.org e aos formulários do Google, abertos só no navegador, depois de clicar.
- O caso criado é do tipo "Imagem íntima divulgada sem consentimento". As evidências são registradas **por
  referência** (nome, local, tamanho, SHA-256). O título **não** usa o nome do arquivo, que pode ser constrangedor.
- Nada desse fluxo é salvo até "Criar caso". Ao sair da tela, as prévias voltam a ficar borradas.
- O **dossiê para advogado** nunca embute imagens nem caminhos completos de arquivo.
- A busca na internet continua exigindo foto **não íntima**, e agora aponta para a aba "Foto íntima".

## Consequências
- O Privora **não encontra a foto em sites**. A tela diz isso, e os links continuam sendo informados pela pessoa.
- A comparação acha cópias do mesmo arquivo ou da mesma foto alterada (girada, espelhada, recortada até 80%).
  **Capturas de tela da página inteira podem não ser reconhecidas.**
- Continua sem rede no app (ADR-0001) e sem guarda de imagens: as miniaturas são decodificadas em memória.
- O app não verifica quem é a pessoa da foto. A declaração e o fluxo apenas local reduzem o abuso, porque nada é
  enviado nem encontrado na internet, mas não o impedem.
- Reavaliar com a Fase B (monitoramento por parceiro) e com revisão jurídica do dossiê.
