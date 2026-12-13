# ADR-0006 — Estratégia de testes sem frameworks externos

- Status: aceito (2026-12-11)
- Alternativas: xUnit/NUnit/MSTest (download via NuGet), FlaUI/WinAppDriver (download).
- Decisão: executor de testes próprio mínimo (`tests/Privora.Tests`, atributo `[Test]` + reflexão) para testes
  unitários e de integração; `tests/Privora.UiTests` usa `System.Windows.Automation` (embutido) para E2E do app e
  do instalador. Todos os dados de teste são sintéticos (imagens geradas em código).
- Consequências: sem dependências; menos recursos de relatório. Saída textual registrada em TEST_REPORT.md.
