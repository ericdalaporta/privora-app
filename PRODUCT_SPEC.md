# PRODUCT_SPEC — Privora (Fase 02)

Versão da especificação: 0.1 (2026-12-11).

## 1. Posicionamento
Privora é uma **central local e privada** para pessoas que enfrentam exposição indevida de conteúdo:
organiza o caso, guarda prazos e comunicações, gera notificações de remoção, aponta canais oficiais
verificados e compara imagens comuns **no próprio computador**. Não monitora a internet, não envia
dados e não garante remoção.

## 2. Usuários-alvo
1. **Vítima adulta** sem conhecimento técnico que precisa agir rápido (principal).
2. **Pessoa de apoio** (familiar, amiga) organizando o caso com consentimento da vítima.
3. **Profissional de acolhimento** (ONG, advocacia) — uso individual no MVP; versão institucional no roadmap.
4. **Criador de conteúdo** com fotos comuns reutilizadas sem autorização (copyright/perfil falso).

## 3. Jornadas
- J1 Primeiro uso: abre o app → onboarding explica o que faz e não faz, privacidade local → canais de
  emergência visíveis → cria primeiro incidente.
- J2 Registrar incidente: título, tipo, plataforma, data de descoberta, descrição → adiciona links (texto),
  evidências (arquivo referenciado + SHA-256, sem cópia) → status.
- J3 Pedir remoção: escolhe modelo (Marco Civil art. 21, denúncia em plataforma, acompanhamento) → app
  preenche com dados do incidente → usuário revisa, copia/salva → registra "pedido enviado" com protocolo
  e prazo → app avisa prazos vencidos.
- J4 Encaminhar a serviço oficial: Recursos → lê elegibilidade e o que o serviço recebe → abre site.
- J5 Comparar imagens comuns: escolhe pasta autorizada (e opcional imagem de referência) → app calcula
  hashes localmente → mostra grupos de duplicatas/semelhantes com distância → nada é salvo por padrão.
- J6 Exportar relatório: incidente → exporta HTML (imprimível em PDF pelo navegador) e JSON.
- J7 Excluir: excluir incidente ou **apagar todos os dados** com confirmação.

## 4. Requisitos funcionais
| ID | Requisito | Origem |
|---|---|---|
| RF01 | CRUD de incidentes (título, tipo, plataforma, datas, descrição, status, tags) | 4.3 |
| RF02 | Linha do tempo por incidente (comunicação, notificação, observação) com data | 4.3 |
| RF03 | Pedidos de remoção (canal, data de envio, protocolo, prazo, status) | 4.3/4.4 |
| RF04 | Painel de prazos: próximos e vencidos | 4.3 |
| RF05 | Evidências por referência: caminho, tamanho, SHA-256, data de registro; sem copiar arquivo | 4.3/10 |
| RF06 | Exportar relatório HTML e JSON de um incidente | 4.3 |
| RF07 | Excluir incidente e apagar todos os dados | 4.1/4.3 |
| RF08 | Modelos de notificação preenchidos automaticamente e editáveis; copiar/salvar .txt | 4.4 |
| RF09 | Catálogo de canais oficiais verificados com elegibilidade, dados recebidos e data de verificação | 4.2/4.4 |
| RF10 | Página de status de integrações: encaminhamento oficial vs. automática indisponível + motivo | 4.5/8 |
| RF11 | Comparação local de imagens: PDQ + dHash, duplicatas exatas (SHA-256) e semelhantes (Hamming) | 4.1 |
| RF12 | Onboarding no primeiro uso, reabrível | 4.5 |
| RF13 | Configurações de privacidade: local dos dados, apagar tudo, sobre/licenças | 4.5/10 |

## 5. Requisitos não funcionais
| ID | Requisito | Critério |
|---|---|---|
| RNF01 | Privacidade | Nenhuma conexão de rede iniciada pelo app; links só abrem no navegador após clique |
| RNF02 | Segurança em repouso | Dados cifrados com DPAPI (CurrentUser) + entropia própria; escrita atômica |
| RNF03 | Logs | Sem conteúdo do usuário; apenas tipo de erro e código |
| RNF04 | Instalação | Instalador .exe por usuário, sem admin, sem pré-requisitos no Windows 10 22H2/11 |
| RNF05 | Desinstalação | Remove programa, atalhos e registro; pergunta antes de apagar dados |
| RNF06 | Desempenho | ≥ 5 imagens/s (1024×768); abertura < 2 s |
| RNF07 | Acessibilidade | Navegação completa por teclado; nomes UIA em controles; respeita alto contraste e escala de texto |
| RNF08 | Idioma | Interface em pt-BR; textos claros, sem jargão |
| RNF09 | Honestidade | Nenhuma tela sugere monitoramento, cobertura ou garantia de remoção |
| RNF10 | Dependências | Zero dependências de terceiros em tempo de execução além do Windows/.NET Framework |

## 6. Limites do MVP
Dentro: RF01–RF13. Fora: monitoramento externo, upload a qualquer serviço, contas/nuvem, OCR, vídeo,
reconhecimento facial (rejeitado por princípio), envio automático de e-mails/denúncias, multiusuário, macOS/Linux.

## 7. Critérios de aceite (verificáveis)
- CA01: criar, editar, reabrir e excluir incidente persiste após reinício do app (teste de integração).
- CA02: arquivo de dados no disco não contém texto legível do incidente (teste de integração).
- CA03: pedido com prazo passado aparece como vencido (teste unitário).
- CA04: SHA-256 de evidência confere com valor conhecido (teste unitário).
- CA05: relatório HTML escapa HTML injetado em campos (teste unitário).
- CA06: PDQ — variações de uma imagem sintética ≤ 31 bits; imagens distintas > 31 (teste unitário).
- CA07: comparador agrupa duplicatas exatas e semelhantes de um conjunto sintético (teste de integração).
- CA08: modelo art. 21 contém campos preenchidos e aviso de não garantia (teste unitário).
- CA09: app abre, navega por todas as seções via UI Automation e fecha sem erro (E2E).
- CA10: instalador instala em pasta de teste, cria desinstalador, desinstala sem resíduos (teste).
- CA11: nenhuma chamada de rede no código (verificação estática no código-fonte e nos binários por nomes de tipos de
  rede como WebClient, HttpClient, WebRequest, Socket, TcpClient, Dns; o `System.dll` do Windows é referenciado, mas
  nenhum desses tipos é usado). Observação: abrir um site oficial do catálogo delega ao navegador padrão, após confirmação.

## 8. Confirmado vs. dependente de autorização externa
- **Confirmado (local):** RF01–RF13.
- **Dependente de parceria/autorização:** envio de hashes a StopNCII/Take It Down, alertas de plataformas,
  status automático de remoção, ThreatExchange.

## 9. Roadmap
1. v0.2: bloqueio por senha opcional (PBKDF2+AES), backup/restauração cifrados, lembretes no Windows.
2. v0.3: migração do núcleo para .NET moderno (se autorizado download do SDK), instalador Inno Setup, assinatura.
3. v0.4: catálogo de canais ampliado (Meta, TikTok, X, YouTube) com verificação periódica; modelos revisados por advogado(a).
4. v1.0: edição institucional (ONGs) e exploração de parcerias legítimas.
