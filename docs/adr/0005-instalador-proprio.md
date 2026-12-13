# ADR-0005 — Instalador próprio por usuário (sem admin)

- Status: aceito (2026-12-11), revisar na v0.3
- Alternativas: Inno Setup (maduro; licença comercial solicitada desde 6.5), WiX (OSMF para uso com receita),
  NSIS (zlib), MSIX (exige assinatura confiável), IExpress (sem desinstalação adequada). Todos exceto IExpress
  exigem download.
- Decisão: `Privora-Setup-<versão>.exe` em C#/WPF com o pacote do app como recurso embutido (zip). Instala em
  `%LOCALAPPDATA%\Programs\Privora`, cria atalho no Menu Iniciar (área de trabalho opcional), registra
  desinstalação em `HKCU\...\Uninstall\PrivoraLocal`, copia o desinstalador. Modo silencioso com parâmetros para
  testes automatizados em pasta isolada.
- Consequências: zero download e zero custo; menos recursos que Inno (reparo, rollback avançado). Sem assinatura →
  aviso do SmartScreen. Migrar para Inno Setup quando houver autorização de download.
