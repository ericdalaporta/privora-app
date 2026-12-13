# BACKLOG

Prioridade: P0 bloqueia distribuição ampla · P1 próxima versão · P2 futuro.

## Dependem do proprietário (autorização/decisão)
- ~~P0 Definir a licença do Privora~~: GPL-3.0 (2026-12-12, ADR-0016). Pendente: entregar o código-fonte junto ao distribuir.
- P1 Teste manual de uma busca real com foto comum própria em cada buscador (o Privora não envia nada sozinho).
- P0 Validar instalação/atualização/desinstalação em **Windows limpo** (VM ou máquina sem ambiente de dev), incluindo
  atalhos, registro em Aplicativos e SmartScreen — não executável neste ambiente.
- P1 Orçamento para assinatura de código (Azure Artifact Signing só EUA/Canadá p/ indivíduos; OV ~US$150–300/ano).
- P2 Autorizar download do .NET SDK para migrar o núcleo para .NET moderno (ADR-0001).
- P2 Revisão dos modelos de notificação por advogado(a); verificação da decisão do STF (Tema 987, art. 19).

## Produto
- P1 Bloqueio opcional por senha (PBKDF2 + AES-GCM/CBC+HMAC) com aviso de irrecuperabilidade.
- P1 Backup/restauração cifrados (arquivo exportável protegido por senha).
- P1 Lembretes de prazo via notificação do Windows (sem serviço residente, ao abrir o app).
- P1 Ampliar catálogo (Meta, Instagram, TikTok, X, YouTube, Kwai, Telegram) com URLs verificadas e data.
- P1 Validar PDQ bit a bit contra vetores oficiais (exige baixar imagens de teste do repositório da Meta).
- P2 Orientação EXIF no comparador de pastas (a cópia limpa da busca web já aplica); HEIC/WebP dependem de codecs do Windows.
- P2 Robustez a recortes maiores que 20% e rotações livres (exige outra técnica; medir falsos positivos antes).
- P2 Reavaliar API oficial de busca reversa se surgir opção gratuita sem faturamento (ADR-0007).
- P2 Edição institucional (ONGs/defensorias): múltiplos casos assistidos, exportação estruturada.
- P2 Parcerias: contato institucional com SaferNet/StopNCII para avaliar encaminhamentos formais.

## Técnico
- P1 Manifesto de DPI Per-Monitor V2 para o app.
- P1 Testes E2E das telas de evidência e exportação (diálogos de arquivo).
- ~~P1 Miniaturas fora da thread de interface~~ feito na 0.2.0.
- P1 Teste manual com Narrador, alto contraste e escala 125–200% nas telas novas.
- P1 Teste automatizado de arrastar e soltar (hoje coberto só pelo campo de caminho).
- P2 Considerar diálogo de arquivo próprio (sem MRU do Windows) para evidências.
- P2 Testar o caminho de instalação real com atalhos e registro em Aplicativos (os testes automatizados usam
  `/noshortcuts /noregistry` para não alterar este computador).
- P2 Migrar instalador para Inno Setup quando houver autorização de download (ADR-0005).
- P2 Localização (en/es) após estabilizar pt-BR.
