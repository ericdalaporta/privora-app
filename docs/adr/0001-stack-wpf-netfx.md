# ADR-0001 — Stack: WPF sobre .NET Framework 4.8.1, compilada com o csc embutido

- Status: aceito (2026-12-11)
- Contexto: ambiente sem git/Node/Python/.NET SDK; baixar toolchains exige autorização específica; orçamento R$ 0;
  público não técnico no Windows; prioridade a privacidade, baixo consumo e instalação simples.
- Alternativas: WPF/.NET 8–10 (MIT, exige SDK e runtime ou pacote de 70–150 MB), WinUI 3 (empacotamento
  complexo), Tauri 2 (Rust+Node+WebView2, cadeia npm/crates), Electron (~150 MB, alto consumo).
- Decisão: WPF em C# 5, compilado pelo `csc.exe` do .NET Framework 4.8.1 (componente do Windows, suporte
  atrelado ao SO). UI construída em código (sem compilação de XAML) para não depender de MSBuild/targeting packs.
- Evidência: PoC (poc/run-poc.ps1) — DPAPI ok, WIC ~59 img/s em 1024×768, janela WPF ok (2026-12-11).
- Consequências: (+) zero dependências de terceiros, binários pequenos, sem runtime a instalar, licenciamento
  trivial, UI Automation nativa para testes e acessibilidade. (−) linguagem C# 5 (sem interpolação, `?.` etc.),
  tecnologia legada, apenas Windows, sem frameworks de teste prontos. Mitigação: núcleo (`Privora.Core`) sem
  dependência de UI exceto decodificação de imagem, portável para .NET moderno quando o SDK for autorizado.
