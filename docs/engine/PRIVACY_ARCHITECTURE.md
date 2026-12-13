# Arquitetura de privacidade do motor

| Princípio | Como está implementado | Verificação |
|---|---|---|
| Nada sai do computador | sem API de rede no código nem nos binários (`Assert-NoNetworkApis` e `Assert-NoNetworkInBinaries` em `build.ps1`, também para `Privora.Engine.exe`) | build |
| Sem reconhecimento facial | o motor compara arquivos (pixels, PDQ, SIFT); não detecta nem identifica rostos; não busca terceiros | revisão de código |
| Imagem íntima só local | ADR-0008; nenhum provedor que envia imagem está `AVAILABLE` (`RegistryOnlyRunsImplementedLocalProviders`) | teste |
| Impressões são dados sensíveis | o cache de hashes é cifrado com DPAPI (CurrentUser) e não deixa o SHA aparecer em claro (`FingerprintCacheRoundTrips…`) | teste |
| Descritores não persistem | SIFT e cinza ficam só em memória durante a comparação | revisão de código |
| Minimização | o veredito guarda números e textos genéricos, não pixels; erros com mensagem genérica, sem conteúdo do arquivo | revisão de código |
| Limites contra arquivos hostis | formato pelos bytes, limite de bytes e de pixels antes de decodificar, exceções tipadas | `RejectsOversizedImagesBeforeDecoding` |
| Benchmark sem dados pessoais | papéis de parede do Windows lidos no lugar e cenas procedurais; saída fora do repositório | metodologia |
| Sem exposição pública | nenhuma porta aberta, nenhum servidor, nenhum envio automático | build e revisão |
| Sem denúncia automática | nenhum código de denúncia ou remoção | revisão de código |

## Riscos que continuam
- Quem tem acesso à conta do Windows consegue abrir o cache (DPAPI protege contra outros usuários e contra o disco
  levado, não contra a própria sessão).
- O CSV do `scan` grava caminhos de arquivos no destino escolhido; a pessoa decide onde salvar.
- O motor serve tanto para achar cópias das próprias fotos quanto para achar fotos de outra pessoa numa pasta local.
  Mitigação: só pastas locais escolhidas pela pessoa, nenhuma busca na internet e nenhum reconhecimento facial
  (ver THREAT_MODEL.md).
