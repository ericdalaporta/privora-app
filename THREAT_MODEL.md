# THREAT_MODEL — Privora 0.1.0

Método: STRIDE simplificado sobre ativos e atores. Data: 2026-12-11.

## Ativos
- A1 Dados de incidentes (descrições, links, prazos, protocolos) — potencialmente sensíveis (vida sexual, LGPD art. 5, II).
- A2 Referências de evidências (caminhos e SHA-256).
- A3 Arquivos do usuário (evidências, imagens analisadas) — nunca copiados.
- A4 Relatórios e textos exportados.
- A5 Integridade do binário/instalador.

## Atores
- T1 Pessoa com acesso físico ao computador ou ao disco (ex.: parceiro abusivo, furto).
- T2 Pessoa com acesso à **mesma conta** Windows.
- T3 Malware na conta do usuário.
- T4 Atacante na rede.
- T5 Uso indevido do próprio app (ex.: tentar localizar/expor alguém).
- T6 Distribuidor malicioso de instalador falso.

## Ameaças e mitigações
| # | Ameaça | Ator | Mitigação | Risco residual |
|---|---|---|---|---|
| 1 | Ler `privora.dat` copiando o disco ou de outra conta | T1 | DPAPI CurrentUser + entropia; teste confirma ausência de texto claro | Baixo (depende da senha da conta Windows) |
| 2 | Abrir o Privora na mesma sessão | T2 | Aviso explícito na Privacidade e onboarding | **Alto** — bloqueio por senha próprio planejado (v0.2) |
| 3 | Malware lê memória/arquivo/área de transferência | T3 | Fora do alcance de um app local; cópia excluída do histórico/nuvem da área de transferência e limpa após 120 s | Alto (inerente) |
| 4 | Exfiltração pela rede / telemetria | T4 | Nenhuma API de rede (verificação no build); sem atualizações automáticas | Muito baixo |
| 5 | Relatório exportado esquecido em pasta compartilhada | T1/T2 | Aviso "sem criptografia" antes de salvar | Médio |
| 6 | Injeção de HTML/script em relatório | — | Escape completo, sem links clicáveis, CSP `default-src 'none'` | Baixo |
| 7 | Abertura de URL maliciosa | T5 | Apenas URLs https do catálogo; confirmação mostra o domínio | Baixo |
| 8 | Comparador usado para vigiar/identificar terceiros | T5 | Sem busca na web, sem reconhecimento facial, sem persistência; confirmação de direito de análise | Baixo |
| 9 | Processar imagens íntimas | T5 | Avisos e encaminhamento ao StopNCII/Take It Down; nada é salvo | Médio (não há como impedir tecnicamente) |
| 10 | Perda de dados por gravação interrompida | — | Escrita atômica (`.tmp` + `File.Replace`) | Baixo |
| 11 | Arquivo corrompido apagado | — | Quarentena, nunca exclusão | Baixo |
| 12 | Logs com dados pessoais | — | Apenas data, área e tipo da exceção (sem mensagem/caminho) | Baixo |
| 13 | Instalador adulterado | T6 | SHA-256 publicado em `dist/SHA256SUMS.txt` | **Médio** — sem assinatura de código |
| 14 | Desinstalação apagar arquivos alheios | — | Remove só itens do `install.manifest` dentro da pasta; dados só arquivos `privora.*` | Baixo |
| 15 | Exclusão "segura" ineficaz em SSD/backup/cópias de sombra | T1 | Sobrescrita + exclusão (inclui cópias em quarentena e arquivos somente leitura); limitação documentada | Médio |
| 16 | Nomes de arquivos de evidência nos "recentes" das caixas de diálogo do Windows | T2 | Fora do controle do app; aviso na tela de Privacidade | Médio |
| 17 | Variável de ambiente redirecionar a pasta de dados (ex.: para pasta sincronizada) | T2/T3 | Redirecionamento só com `PRIVORA_TEST_MODE=1`; teste unitário cobre | Baixo |
| 18 | Exportação JSON revelar caminhos locais/estrutura de pastas | T1/T2 | JSON exportado sem caminhos completos e sem IDs internos; teste cobre | Baixo |
| 19 | Atualização interrompida deixar instalação quebrada | — | Backup dos arquivos substituídos e restauração automática; teste com arquivo travado | Baixo |

## Fora de escopo (v0.1)
Proteção contra administrador local, forense avançada de memória, coerção do usuário.

## Busca na internet (0.2.0)
| Ameaça | Mitigação |
|---|---|
| Upload sem consentimento | O app não tem código de rede. Só abre a página oficial depois de "Sim", com a empresa e a política do site na mensagem. Os buscadores só ficam habilitados com foto escolhida e declaração marcada (vale por foto) |
| Vazamento de localização, câmera ou data na foto enviada | Cópia limpa por padrão (só pixels, orientação aplicada). Aviso de EXIF, XMP, IPTC e texto de PNG. Se a pessoa desligar a cópia limpa, a confirmação avisa o que vai junto |
| Cópia esquecida no disco | `%TEMP%\Privora-busca`, apagada ao trocar de foto, ao fechar, ao abrir e em "Apagar tudo". A exclusão recusa caminhos fora dessa pasta |
| Imagem esquecida na área de transferência | Formatos que excluem histórico e nuvem do Windows. Limpa após 120 s, ao fechar, ao trocar de foto e em "Apagar tudo", só se ainda for do Privora |
| Uso para identificar ou vigiar pessoas | Declaração explícita; sem reconhecimento facial; sem busca automática ou recorrente |
| Abrir site falso | Só URLs HTTPS do catálogo verificado (`IsAllowedUrl`); host mostrado antes de abrir |
| Promessa enganosa de resultado | Texto fixo: "Um resultado vazio não prova que a foto não está na internet"; contagem de buscadores abertos |
