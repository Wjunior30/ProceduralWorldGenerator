# Procedural World Generator

Gerador procedural para Unity, com núcleo de dados em .NET Standard 2.1. O adaptador Unity converte o mundo em Terrain, colisão, rios animados e uma cena explorável em terceira pessoa.

## Sistemas reunidos

- **ProceduralMap:** hash posicional, ruído, relevo, clima, biomas, hidrologia e chunks.
- **SimulationLife:** geologia em várias escalas, rios, personalidade de biomas e cavernas exploráveis.
- **Labyrinthitis:** corredores, salas, arenas, nichos e camadas estruturais do mundo.

## Geração atual

- geração determinística de massas continentais, cadeias montanhosas, sopés, bacias, falhas e planaltos;
- erosão térmica, acabamento fluvial e proteções contra degraus extremos;
- uma bacia principal com rio largo atravessando o mapa, afluentes seletivos, canais profundos e lagoas profundas;
- clima calculado com altitude, latitude, umidade e sombra de chuva;
- cavernas volumétricas, entradas de superfície e uma representação implícita para adaptadores;
- malhas com normais e níveis de detalhe para integração com engines;
- backtest multiseed e diagnósticos de terreno, rios, biomas e cavernas.

Esses sistemas formam uma base funcional e independente de engine. A geração v5 resolve a geologia antes do clima, conserva massa durante a erosão, recalcula a drenagem sobre o terreno final, concentra a água em uma bacia principal e mantém uma única rede subterrânea navegável. O realismo artístico continua evolutivo, mas os bloqueadores estruturais abaixo possuem validação automática multiseed e multirresolução.

## Estado da implementação v4

- **P0 concluído:** geologia estrutural, transporte conservativo, hidrologia final monotônica, cavernas voxel/implícitas derivadas da mesma rede, aberturas de superfície e saídas controladas.
- **P1 concluído como modelo procedural:** perfis geomorfológicos, classificação de formas de terreno, vento 2D configurável, hierarquia fluvial, planícies de inundação e diversidade de biomas.
- **P2 concluído:** geografia estável entre resoluções, saias e malhas de transição para LOD, mapas diagnósticos, imagens de regressão e backtest em múltiplas resoluções.
- Os critérios permanecem documentados abaixo como contrato de regressão, não como lista de tarefas pendentes.

## Prioridades geológicas

### P0 — Correção estrutural

Estes requisitos são o contrato estrutural coberto pela suíte de testes e pelo backtest.

1. **Gerar a geologia antes do clima e dos biomas.** Criar províncias tectônicas, litologia, dureza, estratos, falhas e resistência à erosão. O relevo deve nascer dessa estrutura; solo e bioma devem ser consequências dela.
2. **Substituir o limitador rígido de inclinação.** Usar transporte conservativo de material, talude, deposição e erosão hidráulica. O algoritmo não deve apenas rebaixar pontos altos até um limite fixo.
3. **Resolver a hidrologia sobre o terreno final.** Depois de escavar canais ou alterar encostas, recalcular receptores, vazão e superfície da água. Rios precisam seguir um perfil sempre descendente até uma saída, lago ou sumidouro válido.
4. **Unificar as cavernas.** A malha voxel e o sistema implícito devem representar a mesma rede. Entradas precisam abrir o terreno visível, possuir folga para o jogador e alcançar galerias navegáveis.
5. **Corrigir as condições de borda.** Criar bacias e saídas fluviais controladas em vez de transformar toda célula periférica em uma saída independente.

Critérios mínimos para concluir P0:

- menos de 1% das arestas presas exatamente ao limite de inclinação;
- nenhum receptor de drenagem subindo no terreno final;
- nenhum trecho de rio com superfície hidráulica ascendente;
- pelo menos 90% do volume jogável das cavernas conectado a uma entrada;
- entradas validadas por inclinação, altura livre e percurso contínuo até a superfície;
- conservação de massa na erosão, dentro de uma tolerância documentada.

### P1 — Personalidade geomorfológica

1. **Natural:** alternar planícies, colinas, maciços, vales e bacias sem uma inclinação dominante.
2. **Alpine:** cadeias conectadas, vales glaciais em U, circos, arestas, colos e depósitos de talude.
3. **Canyonlands:** estratos resistentes, mesas, escarpas, cânions tributários e leques aluviais.
4. **Karst:** calcário, dolinas, vales secos, rios sumidouros, ressurgências e cavernas condicionadas pela rocha.
5. **Rolling Plains:** grandes áreas navegáveis, colinas suaves, meandros, várzeas e terraços fluviais.
6. **Glacial:** vales em U, fiordes ou lagos glaciais, morainas, rocha polida e drenagem reorganizada.
7. **Volcanic:** edifícios vulcânicos, caldeiras, derrames, diques, campos de lava e tubos de lava.

Também fazem parte de P1:

- remover a quantização global de planaltos e restringir terraços às formações que realmente os utilizam;
- usar vento bidimensional configurável na simulação de umidade;
- criar confluências, ordem de cursos d'água, meandros, várzeas e deposição aluvial;
- impedir que um único bioma ou uma geologia incompatível domine o mapa sem justificativa do perfil.

### P2 — Robustez, malhas e validação

- preservar a mesma geografia ao alterar somente a resolução da malha;
- costurar bordas entre chunks e níveis de detalhe, com teste automático contra rachaduras;
- adicionar mapas de curvatura, saturação de inclinação, bacias, ordem fluvial e componentes subterrâneos aos diagnósticos;
- criar renderizações de regressão para seeds de referência de cada perfil;
- validar distribuição de áreas planas e íngremes por perfil, em vez de usar um único limite para todos;
- executar backtests em várias resoluções e rejeitar seeds com rios ascendentes, geologia incoerente ou cavernas isoladas.

## Resultado do backtest e limitações conhecidas

O backtest ampliado de outubro de 2026 gerou **700 mundos** (sete perfis, 50 seeds e resoluções 65 × 65 e 129 × 129). Todos concluíram a geração com zero rios quebrados ou ascendentes, zero receptores de drenagem ascendentes, zero cavernas inacessíveis e 100% de alcance subterrâneo. O maior degrau medido foi 15,68 m, abaixo do limite estrutural de 16 m, e a menor nota foi 96,26/100.

Os achados restantes são artísticos: algumas seeds apresentam repetição leve de declives ou proporção de áreas planas fora do arquétipo desejado. Esses casos não criam paredes, rios inválidos ou redes subterrâneas separadas.

Os relatórios completos ficam em `artifacts/backtest/summary.md` e `artifacts/backtest/real-geology-summary.md`. A comparação é qualitativa, baseada em formas e distribuições; a próxima etapa científica é confrontar alturas e drenagem com DEMs reais reamostrados na mesma escala.

## Perfis de terreno

`Natural`, `Alpine`, `Canyonlands`, `Karst`, `RollingPlains`, `Glacial` e `Volcanic`.

```csharp
var settings = TerrainPresetCatalog.Create(TerrainStyle.Karst, size: 129);
var world = new WorldGenerator(seed: 42, settings).Generate();
var report = TerrainDiagnostics.Analyze(world);
var mesh = TerrainMeshBuilder.Build(world.Surface, sampleStep: 1);
```

`SurfaceMap` expõe altura, declividade, curvatura, saturação de inclinação, temperatura, umidade, fluxo, ordem fluvial, bacia, profundidade de água, sedimento, cristas, continentalidade, receptor de drenagem, canal principal, bioma, forma de terreno, abertura de caverna e identidade geológica. `ChunkExtractor` entrega os campos necessários para streaming em qualquer engine.

A etapa final de geologia impõe limites reais de inclinação, remove ápices isolados sem achatar maciços largos e regulariza o perfil hidráulico dos rios. `TerrainDiagnostics` informa tanto o maior degrau entre células quanto o maior ápice local, permitindo rejeitar seeds com agulhas, paredes ou lâminas de água antes da exportação.

## Execução

No Windows, dê dois cliques em `INICIAR-STUDIO.cmd`. O iniciador sobe o gerador local, aguarda a API responder e abre o endereço correto no navegador. Não abra `wwwroot/index.html` diretamente, pois essa página depende do núcleo C# em execução.

```text
dotnet run --project samples/ProceduralWorld.Studio --urls http://127.0.0.1:5179
dotnet run --project samples/ProceduralWorld.Demo -- 2026 Alpine
dotnet run --project samples/ProceduralWorld.Backtest -- 65,129 artifacts/backtest
dotnet run --project tests/ProceduralWorld.Tests
```

Abra `http://127.0.0.1:5179` para usar o **Procedural World Studio**. A ferramenta permite escolher o perfil geológico, a seed, a resolução, a hidrologia, a altura das montanhas, a força do relevo, a erosão, a largura dos rios, a densidade das cavernas e a escala dos biomas. Todos os biomas vêm habilitados e representados por padrão; a lista no painel de parâmetros permite remover individualmente os que não devem participar da geração. A pré-visualização mantém os modos 2D ortográfico e 3D em miniatura, com rotação e zoom, além das camadas de relevo, biomas, água e declividade, diagnóstico automático e exportação da configuração em JSON.

O backtest grava JSON, CSV, resumo Markdown e renderizações PPM de regressão para a seed de referência de cada perfil. Sem argumento de resolução, ele valida 65 × 65 e 129 × 129.

Para ampliar a amostra e executar também a comparação com arquétipos geológicos reais:

```text
dotnet run --project samples/ProceduralWorld.Backtest -- 65,129 artifacts/backtest 50
```

O terceiro argumento define a quantidade de seeds. `real-geology-summary.md` compara relevo relativo, distribuição de declives, drenagem e formas diagnósticas com arquétipos documentados pelo USGS. Essa análise é geomorfológica e não substitui uma comparação célula a célula com um modelo digital de elevação real.

O Studio oferece cinco aparências intercambiáveis sem regenerar o mundo: **mapa técnico**, **estilizado**, **realista procedural**, **satélite** e **miniatura/diorama**. Os níveis baixo, médio e alto ajustam suavização, densidade de detalhes, vegetação e custo do WebGL. A mistura visual considera altitude, declive, bioma e água, funciona no 2D e no 3D e é incluída na configuração JSON exportada.

O Studio é uma ferramenta de autoria separada dos jogos. Ele consome `ProceduralWorld.Core`, mas nenhuma interface do Studio precisa ser incorporada ao HUD do jogo final.

### Criar um projeto Unity

O botão **Criar na Unity** detecta o editor, permite revisar os arquivos e exporta um projeto independente com o [adaptador Unity](adapters/unity/README.md). A Unity constrói a cena na primeira importação; o personagem, a câmera orbital, o rio e os materiais já fazem parte do pacote.

O Studio incorpora os recursos do adaptador e a DLL do núcleo, inclusive quando publicado. Os dados JSON, RAW16 e RAW8 permanecem disponíveis na pasta `ProceduralWorld`. O modo Rios e Lagos gera e apresenta tanto a rede fluvial quanto as lagoas, com superfície, profundidade e interação física na Unity.

O núcleo não abre programas. O Studio só abre a Unity após a autorização na tela de criação. Pastas protegidas são rejeitadas e destinos existentes exigem a opção de substituição.

## Relevo importado (lugar real)

Com `WorldSettings.ImportedHeight` (estilo `Island`), o gerador monta um **lugar real** no lugar da ilha. É assim que o SimulationLife faz o mapa de Campo Grande (MS). Sem esses campos, a ilha sai **idêntica** à de antes (conferido byte a byte).

| Campo | Conteúdo (`Size × Size`, linha z de sul para norte, coluna x de oeste para leste) | Efeito |
|---|---|---|
| `ImportedHeight` | Altura em metros, já acima de `SeaLevel` | Substitui o ruído e a forma da ilha. Ficam de fora a erosão, o rio esculpido, o relaxamento de encostas, o corte de picos e o rebalanceamento de massa. A água sai por **todas as bordas** (`Hydrology.Solve(..., everyEdge)`). Os assentamentos seguem um plano ajustado ao chão, com no máximo 4% de inclinação (`LevelOnSlope`). Clima de Cerrado. Anel de mata na borda (`ImportedForestBorder`, 30 células) |
| `ImportedLandCover` | Classe ESA WorldCover por célula | Biomas: mata → Floresta, arbustos e solo exposto → Savana, área úmida → Pântano, resto → Campo. Densidade da vegetação por classe |
| `ImportedWater` | 0 seco, 1 córrego, 2 rio, 3 lago, 4 área alagada | Substitui os canais deduzidos pela drenagem. Leitos de 0,8 m (córrego) e 1,6 m (rio); cada lago com superfície plana. Os assentamentos evitam a água |
| `ImportedStreets` | `Street(Kind, Name, Cells)` | Ficam em `SurfaceMap.Streets`. Só as avenidas (tipo 1) viram `Road` |
| `ImportedDistrictGrid` + `ImportedDistricts` | Id do bairro por célula (255 = nenhum) e `District(Id, Name, CenterX, CenterZ)` | Viram `Region`/`RegionList` e `SurfaceMap.Districts` |
| `ImportedBuildingHeight` | Altura da construção em metros (0 = nenhuma) | Fica em `SurfaceMap.BuildingHeight`. Livre nas avenidas, na água, no anel da borda e a 2 raios dos assentamentos; a vegetação vai a 0 dentro dos blocos |

Os dados reais (Copernicus GLO-30, ESA WorldCover e OpenStreetMap) são preparados pelos scripts `tools/city-map/*.py` do SimulationLife e montados por `tools/GeneratorParity bake-city`. A ilha clássica continua aqui: `bake 2026 34` no mesmo `GeneratorParity` gera o mapa da ilha, e `same-map` compara o conteúdo de dois mapas.

## Rios e exploração

`RiverSurfaceField` fornece leito, superfície, profundidade e corrente a partir de um único campo refinado. A hidrologia seleciona uma única saída principal, traça o curso mais longo até ela, mantém poucos afluentes e escava lagoas em áreas baixas e suaves. `WaterPhysics` mantém utilitários de submersão, arrasto e empuxo. O adaptador utiliza Terrain nativo, água animada, personagem com caminhada/corrida/salto, câmera com colisão e mouse livre, natação e correnteza.

Na Unity, a física continua amostrando o campo refinado, enquanto a malha visual usa uma grade de 4 m com vértices compartilhados. O shader usa ondas analíticas, reduzindo geometria transparente e custo por pixel sem alterar o curso, a largura ou a profundidade da água.

O jogo aprovado está em `../SimulationLife`, agora um projeto Unity. A antiga pasta de prévia permanece apenas como cópia de trabalho; o repositório do jogo é a referência principal.

Validação do pacote: `dotnet run --project tests/ProceduralWorld.RiverTests`. A suíte verifica física, exportação e inclusão completa do adaptador. A Unity também possui verificações de execução em `ThirdPersonValidation`.

## ESSAS SÃO MINHAS MUDANÇAS

### 18/10/2026 — Otimização usada pelo SimulationLife

- `Erosion.RelaxSlopes` calcula a variação espacial uma vez por célula e a reutiliza nas arestas/iterações. A ordem das transferências, as alturas e os sedimentos foram preservados.
- `SimulationLife/tools/GeneratorParity` aprovou 36 comparações bit a bit contra o algoritmo anterior (três grades, três seeds, dois espaçamentos e dois limites de encosta). O trecho foi aproximadamente 3,9 vezes mais rápido no teste .NET; o jogo inteiro tem outros custos.
- A suíte `ProceduralWorld.Tests` passou. A DLL Release foi sincronizada em `SimulationLife/Assets/Plugins`. Não houve mudança de API pública nem de resultado matemático; nenhuma versão da geração precisou ser alterada por essa otimização.
- O registro completo, as medições na Unity e as pendências deste ciclo estão ao final de `../SimulationLife/README.md`. Sem commit nem push.

### 19/10/2026 — Continuação da otimização do SimulationLife

- `TerrainGenerator.Generate` ganhou uma sobrecarga opcional de diagnóstico por etapa; a chamada sem argumentos foi preservada.
- A classificação climática independente por linha foi paralelizada. A mediana de oito vizinhos usa ordenação direta por inserção, evitando chamadas genéricas repetidas na Unity.
- `RelaxSlopes` pré-calcula também os limites/mobilidade de cada aresta, mantendo a ordem original das transferências. O backtest externo aprovou novamente 36 comparações bit a bit de alturas e sedimentos.
- O roteador das ligações entre assentamentos reaproveita custos quando as estradas não mudam; recalcula quando necessário. As cinco seeds 42, 1, 2026, -9876 e 1337 mantiveram as assinaturas de altura. A validação completa das superfícies e a suíte deste repositório serão repetidas antes da entrega.
- Sem commit nem push; resultados e limites das medições Unity ficam no README do SimulationLife.
- A continuação também removeu rotas de postos descartadas com `Roads=false`, paralelizou as rotas invisíveis independentes e substituiu verificações repetidas de espaçamento por máscaras. Erosão e supressão de picos reavaliam apenas vizinhanças/arestas afetadas, mantendo a ordem original das transferências. As 36 propriedades completas das cinco superfícies passaram contra a DLL original, e a suíte `ProceduralWorld.Tests` passou novamente. Evidência em `SimulationLife/artifacts/full-surface-parity.txt` e `pwg-tests.txt`.
- O roteador rejeita destinos intransponíveis e componentes desconectados antes da busca A*, preservando os resultados. A seed 2026 no projeto completo da Unity caiu de 6.430 para 4.539 ms até o mundo pronto. A comparação completa das cinco superfícies passou novamente após essa alteração.

### 20–21/11/2026 — Relevo importado para o mapa real do SimulationLife

Novo `ImportedRelief.cs` e campos `Imported*` em `WorldSettings`. Em `SurfaceMap`: `Streets`, `Districts` e `BuildingHeight`. `Hydrology.Solve` ganhou saídas por todas as bordas para o relevo real; `IslandSettlements` ganhou `LevelOnSlope`. Sem os campos novos, a ilha não muda: o mapa da seed 2026, terreno 34, sai com o mesmo conteúdo (`same-map`). Testes do gerador (`ProceduralWorld.Tests`) e as 36 comparações bit a bit da erosão aprovados. Em 21/11/2026 o SimulationLife deixou de usar a ilha; ela segue disponível aqui.
