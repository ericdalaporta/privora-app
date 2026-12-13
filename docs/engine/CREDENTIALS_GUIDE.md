# Guia de credenciais

Esta versão não usa credenciais: não há conector de rede. Estas regras valem para qualquer conector futuro e já estão
refletidas no `.gitignore` e no `.env.example`.

1. **Onde guardar**:
   - Gerenciador de Credenciais do Windows (Credenciais genéricas, alvo `Privora/<Provedor>`), criado pela própria pessoa:
     `cmdkey /generic:Privora/GoogleVision /user:api /pass` (o Windows pede a senha sem ecoar);
   - ou um arquivo protegido com DPAPI (CurrentUser) dentro de `%LOCALAPPDATA%\Privora-Local`.
2. **Onde nunca guardar**: código-fonte, executáveis distribuídos, `.env` com segredo, logs, relatórios, dossiês,
   capturas de tela e mensagens de erro.
3. **Leitura**: só no momento da chamada, no processo auxiliar. Nunca entra em exceções, telemetria ou arquivo temporário.
4. **Logs**: chave mascarada, com no máximo os últimos 4 caracteres, e de preferência nem isso.
5. **Rotação e revogação**: no painel do provedor, feita pela própria pessoa. O Privora não cria contas, não aceita termos
   e não ativa faturamento.
6. **Uma conta por pessoa**: criar várias contas para burlar cotas é proibido. Assinatura de chat também não serve como
   crédito de API.
7. **Commit**: `.env`, `.env.*`, `secrets/`, `*.pem`, `*.pfx` e `*.key` estão no `.gitignore`; só `.env.example` (sem
   valores) entra no repositório.
