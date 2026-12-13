# ADR-0002 — Armazenamento local em JSON cifrado com DPAPI

- Status: aceito (2026-12-11)
- Contexto: dados de incidentes são sensíveis (LGPD art. 5, II quando envolvem vida sexual); volume pequeno
  (um usuário); sem dependências nativas.
- Alternativas: SQLite/System.Data.SQLite (binário nativo a baixar), SQLCipher (build/licença), arquivos em
  texto puro (rejeitado), AES com senha própria (adiado para v0.2 — exige UX de recuperação).
- Decisão: um arquivo `privora.dat` = cabeçalho `PRV1` + blob DPAPI (escopo CurrentUser, entropia própria) de
  JSON (DataContractJsonSerializer). Escrita atômica (arquivo temporário + `File.Replace`). Arquivo corrompido é
  renomeado (nunca apagado) e o usuário é informado.
- Diretório: `%LOCALAPPDATA%\Privora-Local`. O nome `%LOCALAPPDATA%\Privora` já existe nesta máquina (instalação
  anterior não relacionada) e **não deve ser reutilizado nem alterado**. Variável `PRIVORA_DATA_DIR` sobrescreve o
  caminho (testes).
- Consequências: protege contra cópia do disco/outra conta Windows; **não** protege contra quem usa a mesma sessão
  Windows ou malware do usuário (documentado em THREAT_MODEL.md). Exclusão segura em SSD não é garantida.
