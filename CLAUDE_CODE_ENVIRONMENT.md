> Atualização de 11/12/2026, posterior ao diagnóstico abaixo. A configuração local passou a Opus com esforço Alto. O arquivo PRIVORA_MASTER.md traz a diretiva de desenvolvimento. A CLI confirmou nove skills e quatro agentes. Acrescentei quatro rotinas próprias de projeto, sem executáveis externos. Use /viabilidade-privora para validar custos e acesso, /validar-imagens para o benchmark local, /acessibilidade-windows para a interface e /entrega-windows para distribuição. A descrição a seguir registra a preparação inicial anterior a essas mudanças.
# Privora • Ambiente do Claude Code

11/12/2026 · Windows · Claude Code 2.1.345 · Claude Desktop Pro

## Como começar

Abra a aba Code em **Este computador → Privora**. A sessão limpa já está aberta. Confira **Opus 5.5**, **Máx** e **Planejamento**. Cole o Master Development Prompt e o escopo real só quando quiser começar. Os dois anexos recebidos repetem a missão de configuração. Nenhuma arquitetura, stack ou implementação foi criada.

O aplicativo informa consumo de **3,5× ou mais** no nível Máx. Foi a opção solicitada. Para economizar, reserve esse nível para decisões complexas e use Médio em tarefas rotineiras. O seletor da conta Pro mostrava também Sonnet 5.5 e Haiku 5.5. Fable 5.2 e o modo rápido indicavam exigência de créditos. Não ativei essas opções, compras, chaves de API, Ultracode ou cobrança adicional. O teste usa a cota do plano. O raciocínio adaptativo e a compactação ficaram sob o controle nativo do Claude.

## O que foi aplicado

Repositório Git novo, branch main, sem remoto. A confiança foi concedida no Desktop apenas para a pasta Privora. O esforço passou de Médio a Máx e a sessão passou de Automático a Planejamento. Se quiser desfazer, restaure esses dois seletores. No teste, uma nova sessão retornou a Médio e Automático. Reapliquei Máx e Planejamento na sessão limpa. Confira os seletores em sessões futuras. Não havia configurações anteriores na pasta nova para substituir. O ZIP funciona como cópia inicial.

- **CLAUDE.md** orienta pesquisa com fontes primárias, comparação de custos e licenças, ADRs, privacidade, testes, revisão e distribuição Windows. O registro de progresso só começa com o desenvolvimento.
- **.claude/settings.local.json** solicita o alias opus, esforço max e modo plan. Restrições de leitura cobrem .env, .env.* e secrets. Elas não substituem isolamento de dados. Não coloque evidências de vítimas ou segredos no projeto. O arquivo é local e ignorado pelo Git.
- **.gitignore** protege contra inclusão acidental de arquivos sensíveis comuns. Sem hooks, permissões irrestritas ou integrações de escrita com GitHub.
- **.claude/agents/** contém quatro agentes. Cada um herda o modelo da sessão e só possui Read, Grep e Glob. Arquitetura compara alternativas e distribuição. Privacidade analisa consentimento, retenção e riscos. Interface verifica usabilidade e acessibilidade. Qualidade confere regressões e evidências. As instruções pedem leituras independentes em paralelo quando úteis e resumos curtos.

## Skills do projeto

| Comando | Origem e licença | Função e teste de uso |
| --- | --- | --- |
| /find-skills | [Vercel](https://github.com/vercel-labs/skills/tree/main/skills/find-skills), MIT | Identificar recursos pelo catálogo antes de instalar. Consultar por design sem instalar nada. |
| /frontend-design | [Anthropic](https://github.com/anthropics/skills/tree/main/skills/frontend-design), Apache 2.0 | Projetar hierarquia e identidade visual. Revisar uma tela sintética em escala reduzida e com teclado. |
| /systematic-debugging | [Superpowers](https://github.com/obra/superpowers/tree/main/skills/systematic-debugging), MIT | Isolar causa antes de corrigir. Reproduzir uma falha intermitente com dados fictícios. |
| /test-driven-development | [Superpowers](https://github.com/obra/superpowers/tree/main/skills/test-driven-development), MIT | Demonstrar um teste falhando, a correção mínima e a regressão passando. |
| /verification-before-completion | [Superpowers](https://github.com/obra/superpowers/tree/main/skills/verification-before-completion), MIT | Exigir evidência recente de execução antes de declarar conclusão. Distinguir teste sugerido de resultado observado. |

A primeira instalação foi find-skills. Segui o procedimento de consulta ao [catálogo](https://skills.sh/) e comparação das fontes. O catálogo indicava forte adoção de find-skills e frontend-design. A seleção considerou também documentação, licença, utilidade sem stack definida e custo de contexto. A consulta não estabeleceu datas de manutenção nem SHAs imutáveis para todas as fontes. Os hashes do pacote identificam as cópias locais.

O método divulgado pela Vercel é `npx skills add https://github.com/vercel-labs/skills --skill find-skills`. Foi usada a instalação por arquivos de projeto documentada pela Anthropic. Os textos foram recuperados das fontes públicas com normalização de espaços. As três skills do Superpowers foram adaptadas para uso avulso, sem scripts auxiliares, referências ao namespace do plugin ou ordens para apagar trabalho. Licenças acompanham os arquivos. Nenhum script externo de instalação foi executado. A CLI opcional npx para buscas adicionais não foi validada.

## Escolhas de integração

A inicialização da CLI registrou os plugins internos cc-plugin-agents-md, cc-plugin-privacy, cc-plugin-plugin-authoring e cc-plugin-verbs. Nenhum plugin externo foi adicionado. A versão já inclui deep-research, code-review, verify, debug, simplify e Plan. O [marketplace oficial](https://github.com/anthropics/claude-plugins-official) e o [Superpowers completo](https://github.com/obra/superpowers) duplicariam parte dessas funções. A revisão de pull requests remotos pode esperar a existência de um remoto autorizado.

A CLI local reportou zero servidores MCP. [Context7](https://github.com/upstash/context7) foi adiado porque consultas sairiam do ambiente e ainda não há bibliotecas selecionadas. [Playwright MCP](https://github.com/microsoft/playwright-mcp) depende de uma superfície de navegador útil. Quando aplicável, preferir perfil descartável e dados sintéticos. Nenhum conector da conta foi alterado.

## Validação e limites

- O executável incluído no Desktop respondeu a --version. A primeira inicialização registrou find-skills sozinha. A segunda registrou individualmente as cinco skills acima, os quatro agentes, o modelo claude-opus-5-5 e permissionMode plan. O evento de inicialização não informou o esforço. Máx foi confirmado no seletor do Desktop.
- Git 2.56.0.windows.4 e Node 24.24.0 responderam no ambiente do Codex. O Git inicializou o repositório. Esses binários pertencem ao Codex. No terminal isolado, claude não estava no PATH e a CLI independente não estava autenticada. O diagnóstico registrou falhas de DNS para a API e o login. Isso não impede o uso da sessão autenticada do Desktop. npm, npx, gh, python, dotnet, rustc, cargo, uv e rg não foram localizados nesse PATH. Nenhum runtime de produto foi imposto.
- Em sessão Pro autenticada, o Opus 5.5 Máx chamou /find-skills, identificou skills.sh, frontend-design e os quatro agentes locais. A chamada não usou internet nem shell para a descoberta. A interface passou de 0% para 2% da janela de cinco horas. Esse indicador é da conta.
- O teste revelou uma sugestão de instalação global sem confirmação no texto da Vercel. Substituí a etapa 6 por revisão de origem e instalação restrita ao projeto. A terceira inicialização local confirmou novamente os cinco nomes, o modelo, o modo e os quatro agentes. O teste da assinatura ocorreu antes dessa adaptação.
- Validei cabeçalhos e permissões locais dos agentes, ausência de comandos dinâmicos nos cinco arquivos principais e exclusões do Git. As outras quatro skills e os quatro agentes foram reconhecidos, mas não executados em tarefas de produto. Nenhum teste de build, publicação ou interface real foi realizado.

## Reprodução

1. Extraia o ZIP em uma pasta vazia. Ele contém a configuração, os textos das skills, as licenças, os agentes e este relatório. Não contém histórico Git, credenciais ou sessões. SHA256SUMS.txt registra as cópias distribuídas.
2. Abra o PowerShell na pasta. Para conferir os arquivos, execute o trecho abaixo antes de editar. Em uma pasta sem repositório, se Git estiver disponível, rode `git init -b main` para criar um histórico novo.
3. No Claude Desktop, escolha Code, Este computador e essa pasta. Confira a origem antes de confiar. Selecione Opus 5.5, Máx e Planejamento. Use a assinatura, sem créditos adicionais. Repita a solicitação “Use find-skills em modo somente leitura para identificar a skill local de design e listar os agentes do projeto, sem instalar ou alterar nada”. Compare com os nomes acima.
4. Para atualizar, revise diferenças, licenças, manutenção e scripts de cada versão. Preserve o ZIP inicial e as adaptações locais. Não aplique atualizações automáticas globais.

```powershell
Get-Content .\SHA256SUMS.txt | ForEach-Object {
    $hash, $arquivo = $_ -split '  ', 2
    if ((Get-FileHash -LiteralPath $arquivo -Algorithm SHA256 -ErrorAction Stop).Hash -ne $hash) {
        throw "Arquivo divergente $arquivo"
    }
}
```

[Skills](https://code.claude.com/docs/en/skills) · [Modelos e esforço](https://code.claude.com/docs/en/model-config) · [Agentes](https://code.claude.com/docs/en/sub-agents) · [Configurações](https://code.claude.com/docs/en/settings) · [Desktop](https://code.claude.com/docs/en/desktop)
