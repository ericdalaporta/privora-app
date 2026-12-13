# Assinatura do instalador pela SignPath Foundation (gratuita)

> **Decisão do proprietário (2026-12-12): assinar pelo programa gratuito da SignPath Foundation para projetos de
> código aberto.** Nenhuma conta foi criada, nenhum pedido foi feito e o repositório continua privado.

Fontes lidas em 2026-12-12: https://signpath.org/, https://signpath.org/terms ("SignPath Foundation conditions for
Open Source projects", sem data de vigência; o código de conduta está marcado como rascunho) e
https://signpath.org/about. A página https://signpath.org/apply não mostrou o formulário nem o prazo de resposta.
Confira de novo antes de pedir.

## Como funciona
- É gratuito para projetos de código aberto.
- O certificado é emitido para a **SignPath Foundation, que aparece como editora** ("publisher") no aviso do Windows.
  O nome "Privora" não aparece como editora.
- Cada versão é assinada só depois de aprovação manual. A SignPath confere automaticamente que o arquivo veio do build
  feito a partir do código-fonte.
- A aceitação é discricionária: a fundação pode recusar o projeto, e não há arbitragem.

## Requisitos e situação do Privora

| Requisito (signpath.org/terms) | Situação | O que falta |
|---|---|---|
| Licença aprovada pela OSI, sem licença dupla comercial, em todos os componentes | **Cumprido**: GPL-3.0 (ADR-0016); o porte do PDQ é BSD | — |
| Nenhum componente proprietário (bibliotecas do sistema são permitidas) | **Cumprido**: só .NET Framework e Windows | — |
| Código-fonte verificável; build automatizado e verificável a partir do fonte, com scripts e configuração de CI no repositório | **Falta** | **Repositório público** (decisão do proprietário) e um build em CI. O `build.ps1` usa o `csc` do .NET Framework, presente nos executores Windows do GitHub Actions; a viabilidade ainda não foi testada |
| Projeto já lançado na forma que será assinada | **Falta** | Publicar a versão (por exemplo, uma *release* sem assinatura) com página de download |
| Funcionalidade descrita na página de download | Parcial | O README serve de base; falta a página de download |
| Projeto mantido ativamente | Cumprido localmente | Fica visível só com o repositório público |
| Sem malware, programas indesejados ou ferramentas de invasão | **Cumprido** no instalador. A NetProbe é uma ferramenta de prova de fornecedores, não um *scanner*; fica fora do que seria assinado | Assinar só o instalador e o app |
| Privacidade: declarar envio de dados ou usar a frase padrão de que nada é transferido sem pedido do usuário | **Cumprido** no app, que não usa rede. O auxiliar só envia depois de pedido explícito, e está fora do instalador | Publicar a frase na página de política de assinatura |
| Não mudar a configuração do sistema sem aviso; ter desinstalação | **Cumprido**: instalação por usuário, desinstalador testado (30/30) | — |
| Metadados: nome do produto igual ao do projeto, versão igual em cada build | **Cumprido** para `Privora.exe`, `Privora.Core.dll` e o instalador (`Privora`, `0.3.0`) | O auxiliar não tem metadados (`0.0.0.0`); acertar antes de assiná-lo, se um dia entrar |
| Página "Code signing policy", com a frase "Free code signing provided by SignPath.io, certificate by SignPath Foundation" e os papéis da equipe | **Falta** | Rascunho abaixo |
| Papéis: autores, revisores e aprovadores | **Falta** | Definir quem é quem; hoje há uma pessoa |
| MFA para todos, na SignPath e no repositório | A confirmar | Ativar MFA na conta do repositório |
| Aprovação manual de cada assinatura | — | O proprietário aprova cada versão |

## Ordem sugerida (cada passo depende de autorização do proprietário)
1. Auditoria local do repositório antes de publicar. Procurar, no conteúdo atual e no histórico do git:
   - dados pessoais, caminhos com nome de usuário, e-mails e chaves;
   - imagens que não sejam sintéticas.

   Sem enviar nada.
2. Decidir tornar o repositório público. Isso também cumpre a obrigação de fonte da GPL-3.0.
3. Build em CI (GitHub Actions, Windows) que rode `build.ps1 -Target all` e os testes que não usam teclado, e publique
   o instalador como artefato.
4. Página de download e de "Code signing policy" (README ou GitHub Pages). Publicar a 0.3.0 sem assinatura.
5. Pedido em https://signpath.org/apply, com MFA ativado.
6. Integração da assinatura no CI, com aprovação manual em cada versão.

## Rascunho da seção "Code signing policy" (para quando houver página pública)
```text
Code signing policy
Free code signing provided by SignPath.io, certificate by SignPath Foundation.
Team roles: Authors and Reviewers — <nome(s)>; Approvers — <nome(s)>.
Privacy policy: This program will not transfer any information to other networked systems unless specifically
requested by the user or the person installing or operating it.
```
O texto em inglês segue a exigência da SignPath. Uma versão em português pode vir junto.
