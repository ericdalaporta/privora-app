# ADR-0016: Licença do Privora: GPL-3.0

- Situação: aceita (2026-12-12, decisão do proprietário)
- Substitui: "todos os direitos reservados" (LICENSE.txt da 0.1.0 à 0.3.0 em desenvolvimento)

## Contexto
Sem licença definida, nenhuma ONG ou clínica podia redistribuir, adaptar ou auditar o Privora formalmente. Para um
programa que promete não enviar dados de vítimas, poder conferir o código é parte da confiança.

## Decisão
- O Privora é licenciado pela **Licença Pública Geral GNU, versão 3 (GPL-3.0)**. Isso vale para todo o repositório:
  app, núcleo, instalador, auxiliar "Buscar na internet", NetProbe, motor e ferramentas.
- `LICENSE.txt` é o texto oficial, sem alterações (35.147 bytes, MD5 `d32239bcb673463ab874e80d47fae504`). Ele foi
  copiado das licenças incluídas no Git para Windows portátil, onde 4 cópias independentes eram idênticas; não houve
  download.
- O aviso de software livre, sem garantia, aparece:
  - em Mais > Privacidade e dados > Sobre e licenças, com o botão "Ver a licença (GPL-3.0)";
  - no instalador, em "Licença (GPL-3.0) e avisos de terceiros".

## Alternativas consideradas
- **Apache-2.0 ou MIT:** adoção mais fácil, mas permitem versões fechadas. Nelas ninguém conseguiria conferir se uma
  cópia modificada envia dados.
- **AGPL-3.0:** acrescenta obrigações para uso em rede. O Privora não roda como serviço, então não traz ganho hoje.
- **Manter fechado:** impede auditoria e adoção por parceiros.

## Consequências
- **Quem distribuir o instalador**, inclusive o proprietário, deve entregar junto o **código-fonte correspondente**
  (GPL-3.0, seção 6). Isso pode ser:
  - um arquivo com o fonte da mesma versão, por exemplo
    `git archive --format=zip -o dist\Privora-<versão>-fonte.zip <tag>`;
  - o repositório público;
  - uma oferta escrita.

  Hoje o repositório remoto é privado. **Antes de distribuir, revise o que vai no pacote de fonte** (só arquivos
  versionados; nada de dados de casos ou chaves).
- O porte do PDQ (BSD 3 cláusulas) é compatível; o aviso dele continua em THIRD_PARTY_NOTICES.txt.
- Bibliotecas GPLv3 antes rejeitadas por "distribuição proprietária futura" (por exemplo, pHash, RESEARCH.md) deixam
  de ter esse impedimento de licença. As outras razões da rejeição continuam valendo.
- A licença não impede mau uso, como acrescentar reconhecimento facial numa cópia. A revisão pro bono pode confirmar
  a escolha e orientar os avisos (docs/revisao-juridica, pergunta 8).
- Cabeçalho de licença em cada arquivo-fonte: opcional, não feito.