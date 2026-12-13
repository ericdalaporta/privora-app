# FEASIBILITY — Avaliação de viabilidade (Fase 01)

Data: 2026-12-11. Base: [RESEARCH.md](RESEARCH.md), [INTEGRATIONS.md](INTEGRATIONS.md), [COST_ANALYSIS.md](COST_ANALYSIS.md).

## Hipótese principal
> Um desenvolvedor independente, com R$ 0, consegue entregar um app Windows que ajude vítimas a
> **organizar incidentes, encaminhar a canais oficiais e gerar notificações de remoção**, com
> **processamento local de imagens comuns** — sem prometer monitoramento externo.

## Problemas separados (seção 8 da diretiva)
| Problema | Viável com R$ 0? | Como | Bloqueio |
|---|---|---|---|
| Processamento de imagem | **Sim** | Decodificação WPF/WIC embutida | — |
| Similaridade (dataset autorizado) | **Sim** | PDQ (porte BSD) + dHash, Hamming, local | Compatibilidade bit a bit com a referência C++ não verificada |
| Acesso autorizado a dados externos | **Não** | — | Nenhuma API pública para apps de terceiros (StopNCII, Take It Down, ThreatExchange, Arachnid) |
| Monitoramento protetivo | **Não** (automático) | Encaminhamento oficial ao StopNCII/Take It Down, que fazem o hashing no site deles | Exige parceria/elegibilidade institucional |
| Gestão de incidentes | **Sim** | Local, cifrado com DPAPI | — |
| Assistência de remoção | **Parcial** | Catálogo verificado + modelos (Marco Civil art. 21) + acompanhamento de prazos | Envio automático indisponível; o usuário envia pelo canal oficial |
| Sustentabilidade comercial | **Incerta** | Ver COST_ANALYSIS (freemium/institucional) | Sem receita comprovada |

**Importante:** hashing local **não** dá acesso a nenhum índice global da internet. O app não fará buscas
na web nem exibirá "cobertura" de monitoramento.

## Menor experimento que pode refutar a hipótese (executado na Fase 03)
1. Compilar com o `csc.exe` embutido um executável WPF que abre janela, cifra/decifra com DPAPI, decodifica
   PNG/JPEG e calcula PDQ — **se falhar, a stack sem download é refutada** e seria preciso pedir autorização
   para baixar o .NET SDK.
2. PDQ: imagem sintética e suas variações (redimensionada, recomprimida em JPEG, com brilho alterado) devem
   ficar a ≤ 31 bits; imagens sintéticas diferentes devem ficar acima de 31 — **se falhar, o porte é inválido**.
3. Desempenho: ≥ 5 imagens/s de 1024×768 em uma CPU comum — abaixo disso, a UX de pastas é inviável.
4. Instalador per-user sem admin instala, cria atalho, registra desinstalação e remove tudo — em pasta de teste.

## Decisão
**Viável** como "central local de proteção e resposta a incidentes", com integrações externas
apresentadas honestamente como **encaminhamentos oficiais**. Monitoramento automático fica no roadmap,
condicionado a parceria (ex.: programa de parceiros do StopNCII é para plataformas, não para apps de vítimas).

## Riscos
| Risco | Impacto | Mitigação |
|---|---|---|
| Usuário inserir imagens íntimas no comparador | Alto (dado sensível) | Aviso explícito; nada é copiado nem enviado; só hashes em memória; encaminhar ao StopNCII |
| Promessa implícita de remoção | Alto (confiança/jurídico) | Textos "não garante remoção"; status manual |
| Links oficiais mudarem | Médio | Catálogo com data de verificação; revisão por versão |
| Ausência de assinatura → SmartScreen | Médio | Documentar; instruções; orçamento futuro |
| .NET Framework legado | Médio (longo prazo) | Núcleo isolado e portável para .NET moderno (ADR-0001) |
| Sem git no ambiente | Médio (rastreabilidade) | CHANGELOG + SHA256; pedir autorização para instalar Git |
| Acesso à máquina por terceiros na mesma conta Windows | Alto | DPAPI protege contra outras contas/discos copiados, não contra a mesma sessão; documentado no THREAT_MODEL |
