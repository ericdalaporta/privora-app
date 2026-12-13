# RESEARCH — Fase 01 (investigação independente)

Data da pesquisa: 2026-12-11. Método: busca pública e leitura direta de fontes primárias
(documentação oficial, repositórios, textos legais). Nenhum dado pessoal foi enviado a terceiros.

Legenda de confiança:
- **[V]** verificado em fonte primária lida nesta sessão;
- **[S]** relatado por busca/secundária, não lido na fonte primária;
- **[N]** não verificado / pendente.

## 1. Ambiente de desenvolvimento disponível (verificado localmente)

| Item | Resultado |
|---|---|
| SO | Windows 11 IoT Enterprise LTSC 2024 (10.0.26100), x64 |
| .NET Framework | 4.8.1 (Release 533509) — componente do Windows [V] |
| Compilador C# | `csc.exe` 4.8.9221.0 do .NET Framework (C# 5) [V] |
| WPF / UI Automation | Assemblies presentes em `Framework64\v4.0.30319\WPF` [V] |
| MSBuild 4 | presente em `Framework64\v4.0.30319` [V] |
| git, node, npm, python, dotnet SDK, rust, go, java, winget | **ausentes** no PATH [V] |
| Instaladores (Inno, WiX, NSIS) | ausentes [V] |

Consequência: qualquer stack diferente do .NET Framework embutido exige **baixar** um SDK/toolchain,
o que requer autorização explícita do proprietário (regras do projeto). Ver ADR-0001.

## 2. Pistas de pesquisa obrigatórias (seção 6 da diretiva)

### 2.1 StopNCII.org (SWGfL, Reino Unido)
- Função: o usuário adulto gera **hash no próprio dispositivo** de imagens/vídeos íntimos; só o hash sai do
  aparelho; o hash é compartilhado com plataformas participantes, que moderam conforme a própria política. [S — stopncii.org/faq, how-it-works]
- Algoritmos: PDQ/PhotoDNA para fotos, MD5 para vídeos. [S]
- Elegibilidade: adultos (fluxo para menores encaminha a NCMEC/IWF); não aceita imagens comerciais. [S]
- Parceria: plataformas aderem por formulário ("Approved Participants" / "Programme Partners");
  contato `joinstopncii@swgfl.org.uk`. **Nenhuma API pública para apps de terceiros foi encontrada.** [S — stopncii.org/partners/join]
- Conclusão para o Privora: **somente encaminhamento oficial** (abrir o site). O Privora não deve gerar
  hashes "em nome" do StopNCII nem processar imagens íntimas.

### 2.2 Take It Down (NCMEC, EUA)
- Função: hash no dispositivo para imagens produzidas **antes dos 18 anos**; lista compartilhada só com
  plataformas participantes; não funciona em serviços criptografados; não impede upload em outros sites. [S — takeitdown.ncmec.org/faq]
- Conclusão: **encaminhamento oficial** para casos envolvendo menores (inclusive adultos sobre conteúdo de quando eram menores).

### 2.3 Meta ThreatExchange / PDQ / TMK
- ThreatExchange (plataforma de troca de sinais) exige aplicativo aprovado/membresia — não acessível a
  desenvolvedor independente sem parceria. [S]
- **PDQ** (hash perceptual de 256 bits) — código aberto no repositório `facebook/ThreatExchange`,
  licença "BSD License … Copyright (c) Meta Platforms, Inc. and affiliates" (3 cláusulas). [V — LICENSE, pdq/README.md, pdq/cpp/hashing/pdqhashing.cpp, downscaling.cpp]
- Detalhes verificados do algoritmo (usados no porte C#): luminância 0.299/0.587/0.114; filtro Jarosz com
  janela `(dim + 2·64 − 1)/(2·64)` e 2 passes de caixa por eixo; decimação 64×64 por amostragem central;
  DCT 16×64 com fator `sqrt(2/64)` excluindo DC; bit = coeficiente > mediana; qualidade = soma de gradientes/90
  limitada a 100; limiar de correspondência ≤ 31 bits; descartar qualidade ≤ 49. [V]
- Vetor de teste publicado (bridge-1-original.jpg) com **duas versões divergentes** no próprio repositório
  (reg_test/expected/out vs bin/README.md). Sem baixar a imagem não há como validar compatibilidade bit a bit. [V]

### 2.4 HMA (Hasher-Matcher-Actioner) e ROOST
- HMA: ferramenta de servidor da Meta (2022) para bancos de hashes e ações de moderação — voltada a
  **plataformas**, não a usuários finais. [S — about.fb.com 2022]
- ROOST (Robust Open Online Safety Tools): organização sem fins lucrativos; projetos Coop e Osprey
  (julho/2025), Coop integra HMA; roadmap público. [S — roost.tools, community.roost.tools/roadmap]
- Conclusão: úteis como referência de arquitetura de *trust & safety* para plataformas; **não aplicáveis**
  a um app desktop de vítimas. Possível parceria institucional futura.

### 2.5 Project Arachnid (C3P, Canadá)
- Rastreador automatizado de CSAM com revisão humana e envio de notificações de remoção; acesso à lista de
  hashes apenas para hotlines/agências parceiras. [S — projectarachnid.ca, protectchildren.ca]
- Conclusão: **fora do escopo técnico**; apenas encaminhamento (Cybertip.ca / SaferNet / NCMEC) quando houver menores.

### 2.6 Chayn
- ONG com guias para sobreviventes de abuso baseado em imagem e ferramenta de cartas de remoção
  ("Survivor AI"/"Advokit", marcada "em desenvolvimento"); repositório citado como MIT, mas só vi espelhos. [S/N]
- Conclusão: encaminhamento para guia oficial (inglês). Modelos de carta do Privora são **próprios**, sem copiar textos da Chayn.

## 3. Marco legal brasileiro (texto oficial lido no Planalto)
- **Marco Civil da Internet, art. 21** (Lei 12.965/2014): provedor que disponibiliza conteúdo de terceiros
  responde subsidiariamente se, após **notificação do participante ou representante legal**, não remover
  diligentemente material de nudez/atos sexuais privados divulgado sem autorização. Parágrafo único: a
  notificação deve conter, sob pena de nulidade, elementos que permitam a **identificação específica** do
  material e a verificação da **legitimidade** do requerente. [V]
- **Art. 19**: regra geral exige ordem judicial específica. O julgamento do STF (Tema 987, 2025) que
  alterou esse regime **não pôde ser verificado** (stf.jus.br retornou 403). [N]
- **Código Penal, art. 218-C** (Lei 13.718/2018): divulgação de cena de sexo/nudez sem consentimento —
  reclusão de 1 a 5 anos; aumento de 1/3 a 2/3 se houver relação íntima ou fim de vingança/humilhação. [V]
- **LGPD** (Lei 13.709/2018): art. 5, II inclui "vida sexual" como dado sensível; art. 18 lista direitos do
  titular (confirmação, acesso, correção, eliminação, portabilidade, revogação…); art. 46 exige medidas de
  segurança desde a concepção; art. 4, I exclui tratamento por pessoa natural para fins exclusivamente
  particulares e não econômicos. [V]
  Implicação: um app 100% local usado pela própria vítima tende ao art. 4, I; se o Privora vier a operar
  serviços (contas, nuvem, parceiros), passa a ser agente de tratamento com obrigações plenas. **Não é parecer jurídico.**

## 4. Canais de apoio no Brasil
- **SaferNet — Central de Denúncias** (`denuncie.org.br` → `new.safernet.org.br/denuncie/`): denúncias
  anônimas de crimes contra direitos humanos na internet. [V]
- **SaferNet — Canal de Ajuda/Helpline** (`canaldeajuda.org.br`): orientação online gratuita, anônima e
  sigilosa por chat/e-mail; foco em crianças/adolescentes e responsáveis; não recebe denúncias. [V]
- Ligue 180 (Central de Atendimento à Mulher) e Disque 100 (direitos humanos): canais governamentais
  amplamente documentados [S]; recomenda-se reconferir antes de cada versão.

## 5. Mecanismos de plataformas
- **Google Busca**: formulários para remover imagens íntimas não consensuais e deepfakes sexuais dos
  resultados; titular ou representante; até 1.000 URLs; revisão em ~48 h; remove apenas da Busca, não do
  site hospedeiro; opção de remover duplicatas. [S — support.google.com/websearch/answer/16305143, 9116649, 13650142]
- Demais plataformas (Meta, TikTok, X, YouTube etc.): possuem centrais de denúncia próprias; URLs **não
  verificadas nesta sessão** → o catálogo do app mostra apenas canais verificados e marca a data de verificação.

## 6. Inteligência competitiva (resumo verificado vs. suposição)
| Produto | Modelo | Fonte | Observação |
|---|---|---|---|
| Loti AI | Freemium: grátis; Premium US$ 25/mês ou US$ 200/ano; planos para figuras públicas sob consulta | lotiai.com/faqs [S] | Monitoramento em nuvem e remoções; alega 95% em 17 h (alegação própria) |
| StopNCII / Take It Down | Gratuito, financiado por ONG/parceiros | [S] | Prevenção por hash; depende da adesão das plataformas |
| Chayn | ONG, gratuito | [S] | Conteúdo educativo + gerador de cartas |
| Serviços de DMCA/copyright (vários) | Assinaturas | [N] | Não verificados individualmente |

Lições aplicáveis: (1) valor percebido está na **remoção assistida e acompanhamento**, não no hashing em si;
(2) monitoramento em escala exige índice/crawler próprio ou parceria — custo incompatível com R$ 0;
(3) espaço para um **organizador local, privado e gratuito** de casos + encaminhamento oficial, em pt-BR.
Ferramentas de busca facial reversa (ex.: PimEyes) foram **rejeitadas** por risco de abuso e conflito com o escopo.

## 7. Alternativas técnicas avaliadas
### 7.1 Framework desktop
| Opção | Licença | Runtime | Prós | Contras |
|---|---|---|---|---|
| **WPF / .NET Framework 4.8.1** | Componente do Windows | Já instalado (Win10 1607+ via update, nativo no Win11 22H2+) [V — política .NET Framework] | Zero download, zero dependência transitiva, binário de KB, UI Automation embutida, acessibilidade madura | C# 5 com csc embutido; tecnologia legada; só Windows |
| WPF / .NET 8–10 | MIT | Exige SDK (download) e runtime ou self-contained (~70–150 MB) | Linguagem moderna, testes com xUnit | Requer autorização de download; pacote maior |
| WinUI 3 / Windows App SDK | MIT | SDK + runtime | Visual Fluent moderno | Complexidade de empacotamento, ferramentas pesadas |
| Tauri 2 | MIT/Apache-2.0 | Rust + Node + WebView2 | Pequeno, multiplataforma | Toolchains ausentes; maior superfície de cadeia de suprimentos (npm/crates) |
| Electron | MIT | Node | Ecossistema web | ~150 MB+, consumo alto de memória, superfície npm |

### 7.2 Hash perceptual
| Opção | Licença | Observação |
|---|---|---|
| **PDQ (porte próprio em C#)** | BSD-3 (Meta) — exige aviso | Padrão de indústria; robusto; 256 bits |
| dHash/aHash (implementação própria) | Própria | Simples, rápido, base de comparação |
| pHash (libpHash) | GPLv3 | Incompatível com distribuição proprietária futura — rejeitado |
| imagehash (Python) | BSD-2 | Requer Python — rejeitado por runtime |

### 7.3 Armazenamento local
| Opção | Observação |
|---|---|
| **JSON cifrado com DPAPI (CurrentUser)** | Embutido (`System.Security.dll`), sem dependências; adequado ao volume de um usuário |
| SQLite (System.Data.SQLite / Microsoft.Data.Sqlite) | Exige download de binários nativos; útil se o volume crescer |
| SQLCipher | Licença/custos de build no Windows; avaliar no futuro |

### 7.4 Instalador
| Opção | Licença / custo | Observação |
|---|---|---|
| **Setup próprio em C# (per-user, sem admin)** | Próprio | Zero download; controle total; menos maduro |
| Inno Setup | Licença tipo zlib; desde 6.5 pede licença comercial a usuários comerciais (não estritamente obrigatória) [S] | Melhor opção madura quando houver autorização de download |
| WiX | MS-RL; uso gerador de receita exige Open Source Maintenance Fee (binários) [S] | Custo potencial |
| NSIS | zlib | Maduro; requer download |
| IExpress (embutido) | Windows | Sem desinstalador nem registro limpo — rejeitado |

### 7.5 Assinatura de código
- Azure Artifact Signing (ex-Trusted Signing): ~US$ 9,99/mês; **indivíduos só EUA/Canadá** [S]; certificado
  OV ~US$ 150–300/ano [S]; nenhum elimina imediatamente o aviso do SmartScreen. → Sem assinatura no MVP (R$ 0).

## 9. Busca reversa de imagens na web (2026-12-12)
Objetivo: a maior cobertura possível, incluindo o Google, para fotos comuns, próprias ou autorizadas, sem custo
adicional, sem scraping e sem upload silencioso. [V] = verificado na fonte primária; [S] = declarado pelo fornecedor.

| Opção | O que a fonte diz | Custo | Conclusão |
|---|---|---|---|
| Google Cloud Vision, Web Detection | Detecta páginas e imagens correspondentes na web [V]; exige projeto com faturamento ativado [V] | 1.000 unidades/mês grátis; depois US$ 3,50 por 1.000 [S] | Oficial, mas exige cartão e envio pela rede pelo app → rejeitada |
| `lens.google.com/uploadbyurl` | Não documentado; o Firefox está removendo o uso (Mozilla bug 2056669) [V]; exige URL pública | 0 | Rejeitada |
| Termos de Serviço do Google | Proíbem acesso automatizado aos serviços sem permissão [V] | — | Raspar Lens/Imagens é vetado |
| Bing Search APIs (incl. Visual Search) | Aposentadas em 11/08/2025 [V] | — | Indisponível; a busca visual segue no site do Bing |
| TinEye | Busca no site gratuita para uso não comercial, com limite de buscas [V]; imagens enviadas não são guardadas [S]; API paga por pacotes [V] | Site 0; API paga | Site: fluxo assistido. API: rejeitada (custo) |
| Yandex Search API (imagens) | Exige conta Yandex Cloud/AI Studio [V]; preço não verificado | ? | Rejeitada; site usado no fluxo assistido com aviso de jurisdição (Rússia) |
| PicImageSearch (MIT) | Biblioteca que acessa páginas de consumo dos buscadores (inclusive Google Lens) [V] | 0 | Licença permite, mas o método é scraping → rejeitada |
| SERP APIs pagas (ex.: Bright Data Google Lens) | Revendem resultados raspados [V] | Pago | Rejeitada |
| dessant/search-by-image (GPL-3.0) | Extensão que abre vários buscadores com a imagem [V] | 0 | Só referência de UX (nenhum código copiado) |

Conclusão: **não há API oficial gratuita que inclua o Google**. O Privora usa um fluxo assistido. A pessoa escolhe a
foto, confirma o uso e o Privora abre a página oficial. A pessoa envia a foto no site, com a cópia limpa que o Privora
preparou. Decisão em ADR-0007.
## 8. Fontes
- https://stopncii.org/faq/ · https://stopncii.org/partners/join/ · https://www.freespeechcoalition.com/blog/integrating-stopnciiorg-into-your-platform
- https://takeitdown.ncmec.org/faq/
- https://raw.githubusercontent.com/facebook/ThreatExchange/main/LICENSE · …/pdq/README.md · …/pdq/cpp/hashing/pdqhashing.cpp · …/pdq/cpp/downscaling/downscaling.cpp · …/pdq/cpp/reg_test/expected/out
- https://about.fb.com/news/2019/08/open-source-photo-video-matching/ · https://about.fb.com/news/2022/12/meta-launches-new-content-moderation-tool/
- https://roost.tools/blog/roost-in-review-a-look-back-on-2025/ · https://community.roost.tools/roadmap.html
- https://projectarachnid.ca/ · https://www.cybertip.ca/app/en/projects-arachnid
- https://chayn.co/resources/support-getting-images-taken-down · https://tools.chayn.co/
- https://www.planalto.gov.br/ccivil_03/_ato2011-2014/2014/lei/l12965.htm · …/2018/lei/l13718.htm · …/2018/lei/l13709.htm
- https://new.safernet.org.br/denuncie/ · https://canaldeajuda.org.br/
- https://support.google.com/websearch/answer/16305143 · https://support.google.com/websearch/answer/9116649 · https://support.google.com/websearch/answer/13650142
- https://www.lotiai.com/faqs
- https://cloud.google.com/vision/pricing · https://docs.cloud.google.com/vision/docs/detecting-web · https://docs.cloud.google.com/vision/docs/setup
- https://bugzilla.mozilla.org/show_bug.cgi?id=2056669 · https://policies.google.com/terms
- https://learn.microsoft.com/en-us/lifecycle/announcements/bing-search-api-retirement · https://support.microsoft.com/en-us/bing/using-bing-visual-search
- https://help.tineye.com/article/239-is-tineye-free-to-use · https://help.tineye.com/article/240-is-there-a-limit-to-how-many-searches-i-can-do · https://help.tineye.com/article/244-does-tineye-keep-images-i-upload-during-a-search · https://help.tineye.com/article/169-purchasing-search-bundles
- https://aistudio.yandex.ru/docs/en/search-api/concepts/image-search · https://yandex.com/support/images/en/loaded-image
- https://github.com/kitUIN/PicImageSearch · https://github.com/dessant/search-by-image · https://docs.brightdata.com/api-reference/serp/google-lens/visual-matches
- https://dotnet.microsoft.com/platform/support/policy/dotnet-framework · https://learn.microsoft.com/lifecycle/faq/dotnet-framework
- https://azure.microsoft.com/pricing/details/artifact-signing/ · https://learn.microsoft.com/windows/apps/package-and-deploy/code-signing-options
- https://docs.firegiant.com/wix/osmf/ · https://jrsoftware.org/isorder-terms.php · https://spdx.org/licenses/InnoSetup.html
