# Auditoria antes de tornar o repositório público (2026-12-12)

A auditoria foi feita só nesta máquina, sem enviar nada a ninguém. Ela cobriu:
- todas as 517 versões de arquivo dos 28 commits (`git cat-file` de cada blob);
- os metadados dos commits, o `.gitignore` e os arquivos versionados.

O conteúdo sensível não foi copiado para este relatório.

## Resultado

| Verificação | Resultado |
|---|---|
| Autores e e-mails dos commits | Só `Claude Code <claude@localhost>` e `Codex <codex@localhost>` |
| Chaves do Google (`AIza…`), chaves privadas, tokens do GitHub, `Bearer`, segredos atribuídos (`key=`, `senha=`…) | **Nenhum**, em nenhuma versão |
| E-mail pessoal do proprietário | **Nenhum** |
| CPF | **Nenhum** |
| Nome do computador | **Nenhum** |
| Imagens, PDFs, executáveis, `privora.dat` ou backups | **Nenhum** no histórico. Total de 12,6 MB, quase tudo CSV de resultados do motor |
| Arquivo de contato Wikimedia ou credencial `Privora/GoogleVision` | **Não versionados**. Foram conferidos só pelo nome, sem abrir o conteúdo |
| Caminhos `C:\Users\…` de outras pessoas | Só nomes sintéticos (`PessoaSintetica`, `PessoaSinteticaZ`, `SintZ`) |
| E-mails citados | Só exemplos (`exemplo.invalid`, `example.org`) e o contato público do StopNCII |
| **Primeiro nome do proprietário** | Estava em 4 arquivos de documentação. **Removido da versão atual** |
| **Nome de usuário do Windows (nome completo) em caminhos** | Estava em 1 log de resultados do motor. **Trocado por `%TEMP%`** |
| **Nome da conta do GitHub** | Estava em `HANDOFF.md` e `docs/PROGRESSO.md`. **Trocado por texto genérico**. Ele continua visível no endereço do próprio repositório |
| Conteúdo de terceiros em `.claude/skills` | Licenças MIT (Vercel; Jesse Vincent) e Apache-2.0 (frontend-design), com os arquivos de licença junto. São compatíveis com a GPL-3.0. Essas skills servem ao desenvolvimento e não vão no instalador |

## O que continua no histórico
As remoções acima valem só da versão atual em diante. **As 36 versões antigas desses 5 arquivos continuam no histórico
do git** com:
- o primeiro nome;
- o nome de usuário do Windows (que inclui o nome completo);
- o nome da conta do GitHub.

Tornar público o repositório atual publica também esse histórico.

Opções, todas decisão do proprietário:
1. **Publicar um repositório novo com histórico único** (recomendado). Um commit inicial com a versão limpa, num
   repositório público novo. O privado atual fica como está, com o histórico completo. Não reescreve nada nem exige
   *force push*. Exige criar um repositório novo, o que é uma ação na conta do GitHub.
2. **Reescrever o histórico do repositório atual** e enviar com *force push*. É destrutivo e não está autorizado.
3. **Aceitar o histórico como está.** O nome completo fica ligado publicamente a um projeto para vítimas, o que pode
   expor o proprietário a assédio.

## Fora do repositório
`docs/RELATORIO-PRIVORA.pdf` não está versionado. Se for incluído, audite-o antes.
