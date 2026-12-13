# Privora

Programa para Windows, **local e privado**, que ajuda quem teve uma foto ou conteúdo exposto sem permissão a
procurar a imagem, organizar o caso, pedir remoções e não perder prazos. Sem conta, sem nuvem e sem conexões de rede
feitas pelo programa.

> O Privora **não vigia a internet**, **não envia nada por você** e **não garante remoções nem que uma foto será
> encontrada**. Em perigo imediato, ligue **190**. Violência contra a mulher: **Ligue 180**.

## O que ele faz (v0.3.0)
A tela inicial tem três caminhos:

- **Buscar por imagem**
  - **Na internet:** arraste uma foto comum (não íntima), sua ou autorizada. O Privora mostra uma prévia e avisa se o
    arquivo guarda localização, câmera ou data. Ele prepara uma cópia sem esses dados e abre o Google Lens, o Bing, o
    TinEye ou o Yandex no seu navegador. Quem envia a foto é você, no site oficial. Nada é enviado sem você ver e
    confirmar. Os links que você encontrar viram um caso com um clique.
  - **Nas minhas pastas:** encontra cópias idênticas e parecidas, inclusive giradas, espelhadas ou recortadas, numa
    pasta deste computador. Tem barra de progresso, cancelamento e o nível de confiança de cada resultado. Fotos com
    pouca informação visual (por exemplo, de uma cor só) são explicadas, nunca dadas como "parecidas".
- **Meus casos:** o que aconteceu, links, pedidos de remoção com protocolo e prazo, linha do tempo e evidências
  registradas por referência com SHA-256 (sem copiar arquivos). Também exporta relatório.
- **Prazos:** pedidos vencidos e próximos, com o próximo passo. Casos encerrados não geram alerta, e isso é explicado.
  Ao abrir, um lembrete diário mostra só as contagens. Ele pode ser desligado.

Novidades da 0.3.0:
- **Foto íntima**, no caso (só para maiores de 18 anos): procura cópias das suas fotos nas pastas que você escolher, com
  prévias desfocadas e confirmação sua. Nada é salvo antes de "Criar caso".
- Checklist guiado de remoção, dossiê para advogado(a) e o guia "Como guardar provas".
- **Senha opcional**: não existe recuperação.
- **Backup cifrado** para levar os casos a outro computador.
- Importação dos resultados do auxiliar "Buscar na internet" como links não conferidos.

Em **Mais** ficam os **Modelos de texto** (Marco Civil art. 21, denúncia em plataforma, acompanhamento e remoção de foto
comum), os **Canais de ajuda** oficiais (SaferNet, StopNCII, Take It Down, Ligue 180, Disque 100…) e **Privacidade e
dados** (dados cifrados com DPAPI, apagar tudo). Atalhos de teclado: Ctrl+1 a Ctrl+5.

### Em prévia (não incluído no instalador)
- **Buscar na internet (auxiliar):** o botão abre um programa separado, `Privora.VisionHelper.exe`, que pode enviar
  uma foto sua ao Google Cloud Vision para listar páginas com cópias. Só envia depois da sua confirmação, a cada foto.
  Exige uma chave do Google Cloud da própria pessoa, com faturamento ativo, guardada no Gerenciador de Credenciais do Windows.
  Na 0.3.0 o auxiliar continua fora do instalador. Ver [docs/ANALISE-AUXILIAR-NO-INSTALADOR.md](docs/ANALISE-AUXILIAR-NO-INSTALADOR.md).
  - A aba **Multibusca** também consulta o Wikimedia Commons e as Wikipédias PT e EN por cópia exata, sem enviar a foto.
  - Gerado com `build.ps1 -Target vision -PreviewDir <pasta>`. Ver [docs/MULTIBUSCA.md](docs/MULTIBUSCA.md) e a
    [ADR-0013](docs/adr/0013-auxiliar-google-vision.md).

## Instalar
1. Execute `Privora-Setup-0.3.0.exe`. Não precisa de administrador nem de nada além do Windows 10/11 atualizado.
2. O instalador **não tem assinatura digital** (custo), então o SmartScreen pode avisar "O Windows protegeu o
   computador". Confira o SHA-256 (abaixo) e, se conferir, clique em **Mais informações → Executar assim mesmo**.
3. Atualizar: rode o instalador novo por cima; seus dados ficam.
4. Remover: **Configurações › Aplicativos › Privora › Desinstalar**. Você escolhe se apaga ou mantém seus dados.

```powershell
Get-FileHash .\Privora-Setup-0.3.0.exe -Algorithm SHA256
```

Dados: `%LOCALAPPDATA%\Privora-Local\privora.dat` (cifrado). Programa: `%LOCALAPPDATA%\Programs\Privora`.
Cópia temporária da busca na internet: `%TEMP%\Privora-busca` (apagada ao trocar de foto, ao fechar e ao abrir).

## Desenvolver
Requisitos: Windows 10/11 com .NET Framework 4.8.x (já incluso). Nenhum SDK ou pacote externo.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Target all
```

- `-Target test`: compila o núcleo e roda os testes unitários e de integração.
- `-Target uitest`: compila o app e os testes E2E; depois rode `.\out\bin\Privora.UiTests.exe`.
- `-Target setup`: gera `dist\Privora-Setup-0.3.0.exe`; teste com `tests\installer-test.ps1`.
  Use `-Previous <instalador antigo>` para testar também a atualização.
- `tools\screenshots.ps1 -OutDir <pasta> [-Photo <foto sintética>]`: captura as telas com dados sintéticos.
- `PRIVORA_DATA_DIR` redireciona a pasta de dados **somente** com `PRIVORA_TEST_MODE=1`.
  `PRIVORA_TEST_NO_BROWSER=1`, junto com o modo de teste, impede abrir navegador e Explorer e mexer na área de
  transferência.
- Os testes E2E usam o teclado (Ctrl+1, Ctrl+5): não use o computador enquanto rodam.

## Documentação
[PRODUCT_SPEC](PRODUCT_SPEC.md) · [RESEARCH](RESEARCH.md) · [FEASIBILITY](FEASIBILITY.md) · [ARCHITECTURE](ARCHITECTURE.md) ·
[SECURITY](SECURITY.md) · [THREAT_MODEL](THREAT_MODEL.md) · [INTEGRATIONS](INTEGRATIONS.md) · [LICENSE_AUDIT](LICENSE_AUDIT.md) ·
[COST_ANALYSIS](COST_ANALYSIS.md) · [BACKLOG](BACKLOG.md) · [TEST_REPORT](TEST_REPORT.md) · [HANDOFF](HANDOFF.md) ·
[CHANGELOG](CHANGELOG.md) · [ADRs](docs/adr/)

## Aviso
Textos e modelos não são orientação jurídica. Use a busca só com fotos comuns, suas ou autorizadas, e nunca para
descobrir quem é uma pessoa. Para imagens íntimas, use os serviços oficiais StopNCII.org e Take It Down.
Licença do Privora: **GPL-3.0** (Licença Pública Geral GNU, versão 3), texto em [LICENSE.txt](LICENSE.txt).
Copyright (c) 2026 Privora contributors. Software livre, sem nenhuma garantia. Quem distribuir o instalador deve
oferecer também o código-fonte correspondente ([ADR-0016](docs/adr/0016-licenca-gpl-3.md)). Componentes de terceiros:
[THIRD_PARTY_NOTICES.txt](THIRD_PARTY_NOTICES.txt).
