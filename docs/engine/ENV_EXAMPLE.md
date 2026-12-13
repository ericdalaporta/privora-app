# Conteúdo proposto para `.env.example`

A ferramenta de edição não pôde criar `.env.example` na raiz porque uma regra de permissão protege arquivos `.env*` (a
regra foi respeitada). Se quiser o arquivo, copie o bloco abaixo para `.env.example`; o `.gitignore` já libera
`!.env.example`. **Esta versão não lê o arquivo**: não há conectores de rede (ADR-0001 e ADR-0010).

```dotenv
# Privora: exemplo de configuração de provedores externos (NÃO contém segredos)
# Credenciais reais ficam no Gerenciador de Credenciais do Windows (docs/engine/CREDENTIALS_GUIDE.md), nunca em .env.

# Orçamento mensal rígido em reais. 0 = nenhuma chamada que possa gerar cobrança.
PRIVORA_PROVIDER_BUDGET_BRL=0

# Wikimedia Commons (busca por SHA-1 de arquivo já publicado). Sem chave; exige User-Agent identificável.
PRIVORA_COMMONS_ENABLED=false
PRIVORA_COMMONS_USER_AGENT=

# Openverse (busca textual; não aceita imagem). Desligado: não serve para achar cópias.
PRIVORA_OPENVERSE_ENABLED=false

# Google Cloud Vision Web Detection: nível D (exige faturamento ativo). Mantido desligado.
PRIVORA_VISION_ENABLED=false
PRIVORA_VISION_CREDENTIAL_TARGET=Privora/GoogleVision

# TinEye API: nível E (só pago). Desligado.
PRIVORA_TINEYE_ENABLED=false
```
