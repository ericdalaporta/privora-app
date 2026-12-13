# Análise: o que mudaria se o auxiliar "Buscar na internet" entrasse no instalador

> **Decisão do proprietário (2026-12-12): na versão 0.3.0 o auxiliar fica fora do instalador.** Se um dia entrar, cada
> pessoa usa a própria chave do Google (BYOK). Este documento só lista o que seria preciso mudar; nada aqui foi feito.

## Hoje (0.3.0)
- O instalador leva só `Privora.exe`, `Privora.exe.config`, `Privora.Core.dll`, `LICENSE.txt` e
  `THIRD_PARTY_NOTICES.txt`.
  - `build.ps1` (Build-Setup) confere que nenhum binário instalado tem API de rede.
- O botão "Buscar na internet" (`MainWindow.OpenVisionHelper`) só abre `Privora.VisionHelper.exe` se ele estiver na
  mesma pasta. Na instalação normal, explica que o auxiliar não está instalado.
- O auxiliar é uma prévia portátil, montada com `build.ps1 -Target vision -PreviewDir <pasta>`. Seus dados ficam em
  `%LOCALAPPDATA%\Privora-Local`: a ponte `ponte\` (ADR-0014) e o contador `VisionBudget`. A chave fica no
  Gerenciador de Credenciais (`Privora/GoogleVision`).

## O que mudaria

| Área | Mudança necessária |
| --- | --- |
| Barreira de rede | O instalador passaria a levar um executável com rede. A verificação de binários deve continuar valendo para `Privora.exe`, `Privora.Core.dll` e o instalador, e ganhar uma lista explícita de exceção só para `Privora.VisionHelper.exe`, conferida por nome e hash |
| Escolha na instalação | Componente opcional, **desmarcado por padrão**, com texto claro: o auxiliar envia a foto escolhida ao Google |
| Chave (BYOK) | Cada pessoa cria o próprio projeto no Google Cloud, ativa o faturamento e cola a chave. O instalador nunca pede nem guarda a chave. É preciso um guia passo a passo e avisos de custo: a cota grátis é de 1.000 unidades por mês e o teto local é de 900 |
| Faturamento da pessoa | O app não pode prometer custo zero. Avisar que o Google pode cobrar acima da cota grátis e recomendar alerta de orçamento no Google Cloud |
| Atualização | Atualizar o auxiliar junto com o app. Manter a credencial e o contador. Se a pessoa desmarcar o componente numa atualização, remover o executável |
| Desinstalação | Remover o executável e a pasta `ponte\` (já é feito). Perguntar se apaga a credencial `Privora/GoogleVision` do Gerenciador de Credenciais (hoje não é tocada). Apagar o contador |
| "Apagar todos os dados" | Incluir o contador e oferecer apagar a credencial |
| Testes do instalador | `installer-test.ps1` passaria a cobrir: instalação com e sem o componente, atualização que acrescenta ou remove o componente, e desinstalação sem resíduos. Sempre sem chave real |
| Assinatura | Dois executáveis a assinar. Um binário com rede sem assinatura tende a gerar mais alertas do SmartScreen e de antivírus |
| Textos e consentimento | Mostrar de novo a declaração de idade e titularidade e o aviso de envio a terceiro. Revisão jurídica (LGPD: dado sensível; termos do Google Cloud) |
| Privacidade e documentação | Atualizar a página Privacidade e dados ("o Privora não faz conexões de rede" passaria a valer só para o app principal), o README, a ADR-0007 e a ADR-0013 |
| Tamanho | Pequeno: o auxiliar é WinForms do .NET Framework, sem pacotes |

## Riscos de incluir
- **Expectativa errada de cobertura.** A cobertura de sites adultos não foi medida (ver
  `PROTOCOLO-VALIDACAO-COBERTURA.md`). Incluir no instalador pode parecer garantia.
- **Barreira para quem mais precisa.** Criar projeto, ativar faturamento e colar chave é difícil para muitas vítimas.
  O BYOK evita custo e servidor do operador, mas deixa a ferramenta só para quem consegue fazer isso.
- **Superfície maior.** Um executável com rede instalado em todas as máquinas, mesmo desmarcado por padrão.

## Recomendação
Manter fora até:
1. o protocolo de cobertura ter rodado com um parceiro;
2. a revisão jurídica estar feita;
3. haver assinatura de código.

Então incluir como componente opcional desmarcado, com o guia de BYOK.
