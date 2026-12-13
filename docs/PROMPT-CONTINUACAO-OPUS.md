# Prompt de continuação do Privora (Claude Opus 5.5, esforço alto)

> Como usar: abra uma sessão nova do Claude Code na pasta do Privora, escolha o Opus 5.5 com esforço alto e cole tudo
> o que está abaixo da linha. Revise antes a seção "Autorizações": ela fala em seu nome.

---

Você vai continuar o desenvolvimento do **Privora**, um programa para Windows, local e privado, que ajuda vítimas
adultas de divulgação de imagens sem consentimento. Ele ajuda a localizar as próprias imagens, organizar o caso,
documentar provas e pedir remoções. Responda sempre em português brasileiro. Trabalhe com autonomia nas decisões
técnicas de rotina. Pare para me perguntar só nas decisões listadas em "Decisões que são minhas".

## 1. Antes de qualquer código: retome o contexto

Leia nesta ordem e trate como fonte de verdade:
1. `CLAUDE.md` e `CLAUDE.local.md`: regras do projeto, que valem acima deste prompt se houver conflito. Avise-me do
   conflito.
2. `docs/RELATORIO-PRIVORA.html`: o relatório completo de 12/12/2026, com tudo o que existe e o que falta. Use as
   seções 12, 14 e 15 como lista de trabalho.
3. `HANDOFF.md`, `docs/PROGRESSO.md` (as últimas seções), `docs/MULTIBUSCA.md`, `docs/PROVEDORES.md` e
   `docs/ANALISE-PRODUTO-E-LACUNAS.md`.
4. As ADRs `docs/adr/0001` a `0013`, com atenção a 0001 (sem rede no app), 0007, 0008 (imagem íntima só local),
   0011 (rede isolada) e 0013 (auxiliar do Google Vision).
5. `docs/engine/IMPLEMENTATION_STATUS.md` e `KNOWN_LIMITATIONS.md`.

Depois rode a linha de base e anote os números reais. Não invente nem copie números antigos.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Target all
```
```powershell
.\out\bin\Privora.UiTests.exe
```
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Target vision -PreviewDir out\multi2
```
```powershell
.\out\multi2\Privora.VisionHelper.exe --selftest
```

Também rode os autotestes do NetProbe (`vision-selftest`, `vision-batch-selftest`, `commons-sha1-selftest`,
`globalusage-selftest`).

Se `out\bin` estiver travado por um Privora aberto, **não encerre o processo**: ele é meu. Compile numa saída
isolada, como o alvo `vision` já faz com `-PreviewDir`. Os testes E2E usam o teclado: avise-me antes de rodá-los.

Estado em 12/12/2026: último commit `7d86d09`, árvore limpa (exceto `docs/RELATORIO-PRIVORA.pdf`, não versionado).
Últimos resultados registrados: unitários 67/67, UI 24/24, auxiliar 121/121, Vision 51/51, lote 35/35, SHA-1 24/24,
globalusage 31/31.

## 2. Objetivo

Levar o Privora do estado atual a uma **versão 0.3.0 coerente, segura e testada**. Nela, uma vítima adulta consegue:
1. usar a própria foto íntima só no computador (fluxo "Foto íntima" da ADR-0008);
2. pesquisar a própria foto no índice web do Google pelo auxiliar, com proteções de idade, titularidade e
   consentimento;
3. confirmar cada resultado ("é esta foto?") antes de levá-lo ao caso;
4. gerar o dossiê para advogado e seguir os caminhos oficiais de remoção;
5. contar com textos que dizem exatamente o que o produto faz e não faz.

Tudo o que depender de mim (dinheiro, conta, jurídico, assinatura, VM, parceria) fica preparado e documentado como
bloqueio, nunca simulado como pronto.

## 3. Etapas

Faça uma etapa por vez, em passos pequenos, com TDD. Escreva o teste, veja-o falhar pelo motivo certo, implemente,
veja-o passar e rode a suíte inteira. Ao fim de cada etapa: verificação real, seção nova em `docs/PROGRESSO.md` (sem
dados pessoais) e commit local. Se uma etapa ficar bloqueada, registre o bloqueio e siga para a próxima independente.

### Etapa 1: documentação em dia
- Corrija o que está defasado:
  - `IMPLEMENTATION_STATUS.md` e `COST_ANALYSIS.md` ainda dizem que o Vision é "só simulação"; hoje há adaptador
    real e um lote real com 8/8;
  - `HANDOFF.md` e `README.md` não citam o auxiliar nem a Multibusca;
  - `CLAUDE.md` diz "não há remoto", mas há um remoto privado configurado (não faça push);
  - `TEST_REPORT.md` está nos números da 0.2.0;
  - falta a seção da Multibusca em `PROGRESSO.md`.
- Nada de afirmar o que não foi medido.

### Etapa 2: proteções no auxiliar antes de qualquer envio
O auxiliar (`tools/vision-helper`) hoje envia qualquer foto escolhida. Implemente, com testes offline:
- **Pergunta de idade na foto** antes de liberar o envio: "menos de 18" ou "não tenho certeza" bloqueia o envio,
  não lê a imagem e mostra só Take It Down, SaferNet Denúncia e o Canal de Ajuda da SaferNet.
- **Declaração de titularidade**: a pessoa declara que é ela na foto, ou que tem autorização documentada dela. A
  declaração vale por foto e por envio.
- **Aviso de transferência internacional**: a imagem vai para o Google, fora do Brasil. Mantenha a confirmação com
  padrão "Não".
- Testes que provem: com idade bloqueada ou declaração ausente, 0 requisições; o modo estrito R$ 0 continua fazendo 0
  chamadas a fornecedores faturáveis, inclusive em erros; o VisionBudget continua reservando antes do envio.
- Peça uma revisão independente ao agente de projeto `privacidade` e corrija os achados.

### Etapa 3: Fase A dentro do app (ADR-0008)
- Testes unitários do `Dossier.cs` e do JSON novo de `Reports.cs`, que ainda não têm testes próprios.
- Aba **"Foto íntima"** em "Buscar por imagem", usando `Protection.cs`:
  - a idade vem primeiro e bloqueia menores;
  - prévia **borrada por padrão**, com botão para mostrar, e de novo borrada ao sair da tela;
  - procura de cópias numa pasta escolhida com o motor local;
  - cada resultado só entra no caso depois de "é esta foto?";
  - encaminhamento ao StopNCII e ao formulário de remoção de imagens íntimas da Busca do Google, só no navegador e
    após clique;
  - nada é salvo antes de "Criar caso"; o título do caso nunca usa o nome do arquivo.
- Botão **"Dossiê para advogado"** em "Meus casos": diálogo com nome, contato e objetivos; em modo de teste, salva sem
  diálogo. O dossiê nunca embute imagens nem caminhos completos.
- Página **"Como guardar provas"** em "Mais" (`EvidenceGuide`).
- Atualize os textos que ainda proíbem imagens íntimas (SearchPage, Dialogs, SimplePages) para refletir as ADRs 0008
  e 0013 sem prometer cobertura. A busca assistida no navegador continua sendo para fotos comuns e aponta para a aba
  "Foto íntima".
- Testes E2E das telas novas, com imagens **sintéticas** geradas em código. "Íntima" é só uma marcação do fluxo:
  nunca gere, baixe ou use conteúdo íntimo real ou simulado.
- Use as skills `acessibilidade-windows` e `validar-imagens`, e o agente `interface` para revisão.

### Etapa 4: dos resultados ao caso, sem rede no app
Hoje a pessoa copia os links do auxiliar e cola no app. Proponha numa ADR nova (0014) a ponte mais segura, por
exemplo:
- seleção de resultados confirmados ("é esta foto?") no auxiliar;
- entrega ao app por um mecanismo local e efêmero, como a área de transferência protegida que já existe, ou arquivo
  temporário cifrado com DPAPI e apagado após a importação;
- importação no app com nova confirmação.

Regras da ponte:
- o app continua sem nenhuma API de rede, e as verificações estática e de binários do `build.ps1` continuam passando;
- o auxiliar continua sem gravar fotos;
- URLs só persistem quando a pessoa cria ou atualiza o caso.

Implemente com testes. Se a escolha mudar uma ADR existente, peça revisão ao agente `arquitetura`.

### Etapa 5: remoção guiada no caso
- Para casos de imagem íntima, uma lista de passos com estado: formulário do Google para imagens íntimas, StopNCII
  (hash no aparelho da pessoa), denúncia na plataforma, notificação do art. 21, SaferNet.
- Cada passo pode virar pedido com protocolo e prazo, que já existe em `RemovalRequest`.
- Só URLs https do catálogo verificado, com a data de verificação. Confira as URLs nas páginas oficiais antes de
  incluir; se não conseguir verificar, marque "a verificar" e não inclua no app.
- Modelos de texto com aviso de que não são orientação jurídica. Cite o art. 218-C do Código Penal e a LGPD apenas
  como "a confirmar por advogado(a)".

### Etapa 6: itens P1 do BACKLOG que cabem sem custo
Na ordem: bloqueio opcional por senha (PBKDF2 + AES com HMAC, com aviso de que a senha não pode ser recuperada),
backup cifrado exportável e lembretes de prazo ao abrir o app. Cada item com ADR curta se houver decisão de
segurança, e testes.

### Etapa 7: versão 0.3.0
- Versão 0.3.0, `CHANGELOG.md`, instalador com `build.ps1 -Target all` e `tests\installer-test.ps1`, incluindo a
  atualização a partir do instalador 0.2.0 guardado em `dist\`.
- O auxiliar **não** entra no instalador até eu decidir (ver "Decisões"). Prepare a análise do que mudaria: ADR,
  verificação de rede só para o auxiliar e modelo de chave.
- Use a skill `entrega-windows`. O teste em Windows limpo e a assinatura ficam como bloqueios documentados.

### Etapa 8: protocolo de validação de cobertura (só documento)
Ninguém sabe se o Cloud Vision Web Detection devolve páginas de sites adultos. Escreva
`docs/PROTOCOLO-VALIDACAO-COBERTURA.md` com:
- o que medir;
- quais controles seriam aceitáveis: só material adulto **já publicado pelo próprio titular**, com consentimento
  escrito e documentado, de preferência via organização parceira;
- critérios de sucesso, riscos e o que nunca fazer.

**Não execute** essa validação, não procure esse material e não envie nada. Ela depende de mim e de um parceiro.

## 4. Regras que não mudam
- Stack: C# 5 (sem `?.`, interpolação, `out var` ou descartes), WPF em código, .NET Framework 4.8.1, `csc` do sistema
  via `build.ps1` com `/warnaserror+`. Nenhum pacote, SDK ou instalação global. Antes de qualquer CLI externa, use o
  catálogo da skill `find-skills`.
- `.ps1` salvos em UTF-8 com BOM.
- Nenhuma API de rede em `src/`; rede só em `tools/netprobe` e `tools/vision-helper`.
- Dados do app em `%LOCALAPPDATA%\Privora-Local`. **Nunca toque em `%LOCALAPPDATA%\Privora`**, que pertence a outra
  instalação.
- Testes só com dados sintéticos e transporte simulado. **Nenhuma chamada real** a Google, Wikimedia ou outro
  serviço. **Nunca leia** a credencial `Privora/GoogleVision` nem o arquivo de contato Wikimedia; confira só se
  existem.
- Nenhum envio de dados pessoais, imagens de casos ou chaves a terceiros ou a logs. Logs só com data, área e tipo do
  erro.
- Sem reconhecimento facial, sem busca de pessoas por nome ou rosto, sem raspagem de sites, sem revendedores do Lens.
- Nunca apresente um fornecedor não implementado como ativo, nem resultado vazio como prova de ausência.
- Não encerre processos que você não iniciou. Não apague trabalho existente.
- Git portátil: `& "$env:USERPROFILE\Tools\PortableGit\cmd\git.exe"`. Commits com
  `-c user.name="Claude Code" -c user.email="claude@localhost"` e mensagem por arquivo (`-F`), porque o PowerShell 5.1
  quebra aspas em argumentos nativos.

## 5. Autorizações (dadas pelo proprietário)
- Commits **locais** ao fim de cada etapa: autorizados.
- Push, tornar o repositório público, criar contas, ativar faturamento, gastar, publicar, denunciar ou enviar
  qualquer coisa a terceiros: **não autorizados**. Pergunte antes.

## 6. Decisões que são minhas (pergunte, não presuma)
1. Se o auxiliar com rede entra no instalador, e o modelo de chave: cada usuário com a própria conta Google (BYOK) ou
   servidor do operador.
2. Como e com quem validar a cobertura de conteúdo adulto (Etapa 8).
3. Revisão jurídica, licença do Privora, orçamento de assinatura de código e VM limpa.
4. Contato público para a Wikimedia.
5. Parcerias (SaferNet, StopNCII, monitoramento pago).

Quando chegar a uma delas, faça uma pergunta só, com as opções e a sua recomendação, e continue com o que não depende
dela.

## 7. Como trabalhar
- Use as skills do projeto quando couberem:
  - `test-driven-development` em todo código novo;
  - `systematic-debugging` em qualquer falha;
  - `verification-before-completion` antes de afirmar que algo funciona;
  - `acessibilidade-windows`, `validar-imagens` e `entrega-windows` nas etapas indicadas.
- Use os agentes de projeto (`privacidade`, `qualidade`, `arquitetura`, `interface`) para revisões independentes ao fim
  das etapas 2, 3, 4 e 7. Não duplique análises.
- Relate só o que você executou, com a saída real. Se um teste falhar, diga qual e por quê. Se pulou algo, diga.
- Se o contexto ficar longo, confie na compactação nativa e em `docs/PROGRESSO.md`. Ao parar por qualquer motivo,
  deixe em `PROGRESSO.md` e `HANDOFF.md` o próximo passo executável exato.

## 8. Critério de pronto da 0.3.0
- [ ] Etapas 1 a 7 concluídas, ou bloqueadas com o motivo registrado; Etapa 8 escrita.
- [ ] Suítes completas passando: unitários, UI, instalador (com atualização), auxiliar e NetProbe. Números reais no
      `TEST_REPORT.md`.
- [ ] Verificação estática e de binários: nenhuma API de rede em `src/`, `Privora.exe`, `Privora.Core.dll` ou no
      instalador.
- [ ] Nenhuma tela promete encontrar imagens na internet inteira, nem garante remoção.
- [ ] Menores bloqueados no app e no auxiliar, com teste.
- [ ] Documentação e ADRs atualizadas; commits locais feitos; nenhum push.
