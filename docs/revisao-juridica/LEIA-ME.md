# Pacote para revisão jurídica pro bono

> Decisão do proprietário (2026-12-12): a revisão jurídica dos textos será **pro bono**, com uma clínica jurídica
> universitária ou uma ONG de direitos digitais, **antes de distribuir a 0.3.0 a vítimas**. Nenhum contato foi feito
> ainda.

## O que entregar a quem revisar
- `TEXTOS.md`: os modelos de notificação, o checklist de remoção, as referências legais do dossiê e os canais de ajuda,
  como aparecem no app. Foi gerado com um caso **sintético**.
- `dossie-exemplo.html`: um dossiê para advogado(a) gerado com o mesmo caso sintético.
- `../PROTOCOLO-VALIDACAO-COBERTURA.md`, seções 2, 3 e 6, para o termo de consentimento.
- Para regenerar depois de mudar textos:
  `powershell -NoProfile -ExecutionPolicy Bypass -File tools\exportar-textos-juridicos.ps1`

**Nunca envie** dados de casos reais, arquivos de evidência, o `privora.dat`, backups ou chaves. O pacote foi feito
para não precisar deles.

## Perguntas para a revisão
1. **Notificação extrajudicial (art. 21 do Marco Civil):**
   - o fundamento e o texto estão corretos;
   - o texto exige o mínimo necessário (URL específica, identificação de quem pede, representação quando outra pessoa
     age pela vítima);
   - há algo que exponha a vítima sem necessidade.
2. **Checklist de remoção:**
   - a ordem dos passos e os textos de cada um;
   - a nota sobre art. 21, art. 218-C do Código Penal e LGPD, hoje marcada "a confirmar por advogado(a)";
   - a orientação de não anexar a imagem íntima em denúncias.
3. **Referências legais do dossiê** para cada tipo de caso: estão certas, atualizadas e sem promessas? O que falta (por
   exemplo, a Lei 13.718/2018, o ECA para menores, a Lei Maria da Penha)?
4. **Dossiê para advogado(a):**
   - se o formato ajuda o atendimento;
   - se a cadeia de integridade por SHA-256 tem valor probatório;
   - o que recomendar sobre ata notarial.
5. **Avisos de privacidade e LGPD** no app:
   - o que o Privora guarda;
   - os limites da proteção;
   - a senha sem recuperação;
   - o backup.
6. **Auxiliar "Buscar na internet":**
   - a declaração de idade e titularidade;
   - o aviso de envio internacional ao Google (LGPD, transferência internacional e dado sensível);
   - o aviso de faturamento.
7. **Termo de consentimento do protocolo de cobertura** (seção 3 do protocolo): requisitos para material adulto já
   publicado pelo titular, revogação e guarda.
8. **Licença do Privora:** hoje "todos os direitos reservados". A escolha é uma decisão separada do proprietário, mas
   a revisão pode orientar.

## Textos que só existem na interface
Ficam no código do app e do auxiliar e não entram no `TEXTOS.md`. Para revisá-los, use capturas de tela com dados
sintéticos (`tools\screenshots.ps1`) ou leia os arquivos:
- `src/Privora.App/SimplePages.cs`: Privacidade e dados, Como guardar provas, Prazos.
- `src/Privora.App/IntimatePanel.cs`: aba Foto íntima (idade, avisos, canais para menores).
- `src/Privora.App/Dialogs.cs`: onboarding, dossiê, senha e backup.
- `tools/vision-helper/Safeguards.cs` e `HelperForm.cs`: declaração, consentimento de envio e faturamento.

## Depois da revisão
Registre as mudanças e quem revisou (sem dados pessoais) em `docs/PROGRESSO.md`. Remova os "a confirmar por
advogado(a)" só nos pontos efetivamente revisados.