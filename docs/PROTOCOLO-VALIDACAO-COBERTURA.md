# Protocolo de validação de cobertura em sites adultos

> **Situação: proposta, não executada.** Nenhum material foi procurado, baixado ou enviado. Rodar este protocolo depende
> de decisão do proprietário, de uma organização parceira e de revisão jurídica. Escrito em 2026-12-12, Etapa 8 do plano
> da 0.3.0.

## 1. Pergunta
O Google Cloud Vision Web Detection, usado pelo auxiliar "Buscar na internet" (ADR-0013), devolve páginas ou arquivos
de **sites adultos** quando recebe uma imagem íntima publicada lá?

Hoje ninguém sabe. Os testes feitos até agora usam imagens públicas comuns, como retratos e obras do Wikimedia. Eles
mostram que o caminho técnico funciona, mas **não dizem nada** sobre conteúdo adulto. Os buscadores gerais aplicam
filtros de conteúdo explícito, e o resultado pode ser diferente. Este protocolo existe para não se tirar essa conclusão
sem prova. O Privora também não deve prometer cobertura que não foi medida (ANALISE-PRODUTO-E-LACUNAS §7).

## 2. O que nunca fazer
- Nunca usar imagem de pessoa que não deu consentimento escrito para **este teste**, nem material de casos de vítimas,
  mesmo com autorização para outra finalidade.
- Nunca usar material envolvendo menores de 18 anos, nem em caso de dúvida sobre a idade. Se surgir esse material em
  qualquer etapa, pare o teste e encaminhe apenas pelos canais oficiais (SaferNet; NCMEC/Take It Down), sem baixar,
  guardar ou reenviar.
- Nunca procurar, baixar ou rastrear sites adultos para montar o conjunto de teste: a lista de onde cada imagem está
  vem do titular ou do parceiro.
- Nunca gerar imagem íntima sintética, manipulada ou "deepfake" para usar como controle.
- Nunca guardar as imagens no repositório, em logs, em relatórios ou em máquinas de desenvolvimento. Relatórios usam só
  identificadores e hashes.
- Nunca enviar a outro serviço além do Google Cloud Vision, no projeto e com a chave do próprio titular ou parceiro
  (BYOK, decisão de 2026-12-12).
- Nunca apresentar resultado vazio como prova de que a imagem não está na internet.
- Nunca usar o resultado para prometer remoção ou cobertura no produto sem revisão do texto.

## 3. Controles aceitáveis
Só imagens que já cumpram todas estas condições:
1. **Já publicadas pelo próprio titular**, adulto, em sites adultos públicos: por exemplo, um(a) criador(a) de conteúdo
   adulto, no próprio perfil.
2. **Consentimento escrito e documentado** para este teste, específico e revogável. O documento diz:
   - quais imagens entram;
   - quais páginas de origem são conhecidas;
   - que as imagens serão enviadas ao Google Cloud Vision;
   - quem verá os resultados;
   - por quanto tempo algo será guardado.
3. **De preferência por meio de uma organização parceira**: uma associação de trabalhadores(as) do sexo ou de criadores,
   ou uma ONG de proteção digital. Ela faz a ponte com os titulares, guarda os termos e pode conferir a identidade e a
   idade.
4. **Lista de verdade conhecida**, fornecida pelo titular: os endereços (páginas e arquivos) onde cada imagem está
   publicada, com a data da conferência.

Controles **negativos**, obrigatórios em cada lote:
- imagens do mesmo titular que **nunca foram publicadas**, também com consentimento;
- imagens comuns geradas na hora, como nos testes atuais.

Elas medem falsos positivos.

## 4. O que medir
Para cada imagem e cada envio:

| Medida | Definição |
| --- | --- |
| Revocação por página | Páginas da lista de verdade devolvidas ÷ páginas da lista de verdade |
| Revocação por arquivo | Arquivos da lista devolvidos (correspondência integral ou parcial) ÷ arquivos da lista |
| Alguma correspondência | A imagem teve pelo menos uma página ou arquivo da lista? (sim/não) |
| Endereços fora da lista | Endereços devolvidos que não estão na lista; o parceiro confere se são cópias reais (vazamentos) ou erros |
| Precisão | Endereços confirmados como cópia ÷ endereços devolvidos. Quando nada é devolvido, fica indefinida |
| Falsos positivos nos negativos | Qualquer endereço devolvido para uma imagem nunca publicada |
| Estado da resposta | Encontrado, nenhuma correspondência, cota, erro do provedor, falha de rede (como no auxiliar) |
| Custo e tempo | Unidades cobradas e tempo por envio |

Separar os resultados por:
- domínio (cada site adulto);
- tipo de correspondência (integral, parcial, página);
- idade da publicação;
- variação da imagem: original, recortada pelo próprio site, com marca d'água.

Repetir o lote depois de 30 dias para ver a estabilidade.

Os denominadores e a amostra entram no relatório, com intervalos de confiança. Com menos de 30 imagens por domínio, o
resultado é **exploratório** e não serve para afirmar cobertura.

## 5. Critérios de sucesso
Definidos **antes** de rodar e só alterados com registro:
- **Pode-se dizer "o auxiliar às vezes encontra páginas em sites adultos"** se:
  - a revocação por página for maior que 0 em pelo menos 2 domínios;
  - houver pelo menos 30 imagens de pelo menos 5 titulares;
  - não houver nenhum falso positivo nos negativos.
- **Pode-se recomendar o auxiliar para esse uso** se a revocação por página for de pelo menos 50% nos domínios mais
  comuns da lista. O texto do produto deve trazer a revocação medida e a data.
- **Se a revocação for 0 ou próxima de 0**, o produto diz claramente que o auxiliar **não encontra** conteúdo em sites
  adultos e indica as alternativas: StopNCII, denúncia na plataforma, parceria ou monitoramento especializado.
- Nenhum resultado, positivo ou negativo, autoriza dizer que uma imagem "não está na internet".

## 6. Procedimento (quando autorizado)
1. **Antes.** Exigir:
   - aprovação do proprietário;
   - revisão jurídica dos termos de consentimento, da LGPD (dado sensível, art. 5º, II e art. 11) e dos termos do
     Google Cloud;
   - acordo com o parceiro.
2. **Ambiente.** Usar:
   - um computador dedicado do parceiro, com disco cifrado;
   - o auxiliar em prévia portátil;
   - a chave do parceiro ou do titular, com orçamento e alerta de faturamento definidos por eles.
3. **Receber as imagens.** O parceiro entrega as imagens e a lista de verdade, numa pasta local. O operador do Privora
   não recebe as imagens: ele recebe só os resultados com identificadores.
4. **Rodar.** Rodar o lote pelo auxiliar com a declaração de idade e titularidade, um envio por imagem. Gravar só:
   - o identificador da imagem;
   - o hash;
   - o estado;
   - os endereços devolvidos;
   - o tempo.
5. **Conferir.** O parceiro confere os endereços fora da lista. Pessoas com apoio psicológico disponível, pois o
   material é explícito.
6. **Relatório.** Calcular as medidas e escrever o relatório no formato da seção 8.
7. **Depois.** Apagar as imagens e os resultados com endereços no prazo combinado. Guardar só o relatório agregado.

## 7. Riscos e como reduzir
| Risco | Redução |
| --- | --- |
| Exposição do titular, porque o Google recebe a imagem | Consentimento específico; envio síncrono (sem armazenamento, segundo a documentação do Google, não verificável); só imagens já públicas |
| Material de menores no meio dos resultados | Conferência feita pelo parceiro, parada imediata e canais oficiais; nada é baixado |
| Abuso do Privora para procurar terceiros | Teste só com o titular; o produto mantém a declaração de idade e titularidade |
| Custo inesperado | Orçamento definido pelo parceiro; limite local do auxiliar (900 em 32 dias) |
| Conclusão exagerada | Critérios de sucesso definidos antes; amostra pequena declarada como exploratória |
| Termos do Google sobre conteúdo adulto | Revisão jurídica antes de rodar; parar se o provedor recusar |
| Desgaste de quem confere | Lotes pequenos, revezamento, apoio psicológico |

## 8. Formato do relatório
- Data, versão do auxiliar, região do projeto do Google.
- Número de titulares, de imagens e de domínios, sem nomes.
- Tabela de medidas por domínio, com denominadores e intervalos de confiança.
- Falsos positivos nos negativos.
- Estados de erro e custo.
- Limitações e o que **não** pode ser concluído.
- Confirmação de que as imagens e os resultados com endereços foram apagados.

## 9. Decisões do proprietário
- **Decidido (2026-12-12): a validação será feita com uma organização parceira.** Não haverá validação própria sem
  parceiro, nem serviço pago de monitoramento. Até o protocolo rodar, não se promete cobertura.
  O app e o auxiliar dizem hoje que o Privora não vigia a internet e que resultado vazio não prova ausência. Desde 2026-12-12, o
  app e o auxiliar também avisam explicitamente sobre sites adultos (`CoverageNotice`).

Pendentes:
- Quando rodar.
- Qual organização parceira contatar e quem paga o uso do Google Cloud (BYOK do parceiro ou do titular).
- Revisão jurídica: consentimento, LGPD e termos do provedor.
- Onde o relatório agregado será publicado, se for.
