# SECURITY — Política e controles

## Controles implementados (v0.1.0)
- Dados em repouso cifrados com DPAPI (CurrentUser) e entropia própria; escrita atômica.
- Nenhuma API de rede no código distribuído: verificação automática em `build.ps1` sobre o código-fonte e também
  sobre os binários (`Privora.Core.dll`, `Privora.exe`, instalador) antes de empacotar.
- Textos copiados (modelos) vão à área de transferência marcados para não entrar no histórico nem na sincronização
  em nuvem do Windows e são limpos após 120 s, se ainda forem o conteúdo atual.
- A pasta de dados só pode ser redirecionada (`PRIVORA_DATA_DIR`) quando `PRIVORA_TEST_MODE=1`, usado pelos testes;
  sem isso, o app e o desinstalador usam sempre `%LOCALAPPDATA%\Privora-Local`.
- Falhas de gravação revertem a edição em memória e são comunicadas; o instalador faz backup dos arquivos
  substituídos e os restaura se a atualização falhar.
- Abertura de links externos limitada ao catálogo https verificado, com confirmação.
- Relatórios HTML com escape, sem links clicáveis e com Content-Security-Policy restritiva.
- Logs sem conteúdo do usuário. Mensagens de erro genéricas, sem caminhos ou dados.
- Instalação por usuário (`asInvoker`), sem privilégios de administrador, desinstalação baseada em manifesto.
- Instância única por pasta de dados.
- Sem credenciais, chaves ou segredos no repositório ou nos binários.
- Dependências de terceiros em tempo de execução: nenhuma (apenas Windows/.NET Framework). PDQ portado com aviso BSD.

### Busca na internet (0.2.0)
- Sem API de rede: a pessoa envia a foto no site oficial depois de confirmar (ADR-0007).
- Cópia limpa sem metadados, em `%TEMP%\Privora-busca`, com exclusão restrita a essa pasta; área de transferência com
  exclusão de histórico e nuvem, limpa após 120 s, ao sair, ao trocar de foto e em "Apagar tudo".
- Modo de teste sem navegador exige `PRIVORA_TEST_MODE=1` e `PRIVORA_TEST_NO_BROWSER=1` juntos.
## Limitações conhecidas
Ver [THREAT_MODEL.md](THREAT_MODEL.md): acesso à mesma conta Windows, malware local, ausência de assinatura de código,
exclusão segura não garantida em SSD, nomes de arquivos/pastas recentes guardados pelo próprio Windows nas caixas
de diálogo de arquivo (fora do controle do app; documentado na tela de Privacidade).

## Relatar vulnerabilidades
Ainda não há canal público (projeto não publicado). Quando houver repositório público, definir e-mail/formulário de
divulgação responsável aqui. Nunca envie evidências pessoais ao relatar um problema.

## Verificação do instalador
```powershell
Get-FileHash .\dist\Privora-Setup-0.1.0.exe -Algorithm SHA256
```
Compare com `dist/SHA256SUMS.txt` gerado no build.
