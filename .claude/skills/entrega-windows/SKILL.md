---
name: entrega-windows
description: Use para planejar, montar e validar o instalador ou artefato distribuível do Privora no Windows.
---

1. Compare formatos compatíveis com a stack validada, instalação por usuário, pré-requisitos, assinatura, manutenção, custos e funcionamento offline. Priorize instalador .exe quando adequado. Documente ferramentas, versões, dependências e instruções reproduzíveis. Não compre certificados, publique arquivos ou desative proteções.

2. Construa em diretório isolado. Examine o conteúdo final para excluir segredos, logs, dados pessoais, arquivos do ambiente de desenvolvimento e testes. Registre tamanho, SHA-256, versão, arquitetura, licença e status real da assinatura.

3. Quando houver Windows limpo isolado, teste como usuário comum sem SDK. Instale em caminho com espaços e acentos, abra offline, crie um caso sintético, exporte, reabra, atualize e desinstale. Verifique preservação ou exclusão conforme escolha explícita. Nunca desinstale software do usuário para testar.

4. Registre em TEST_REPORT.md comandos, ambiente, saída observada e falhas. Diferencie build, inicialização e instalação comprovada. Se faltar ambiente limpo, entregue roteiro e marque o teste pendente. Fonte https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/
