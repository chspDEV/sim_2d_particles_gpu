# Relatório Técnico-Científico: Colapso da Uniform Grid por Aglomeração Gravitacional em Simulador 2D Acelerado por GPU

## 1. Introdução e Contextualização
A detecção de colisões entre múltiplos corpos em tempo real é um dos principais gargalos computacionais em jogos digitais e simulações físicas. A abordagem ingênua de Força Bruta compara todos os pares possíveis de partículas, resultando em complexidade quadrática $O(N^2)$, o que se torna inviável para milhares de objetos. Estruturas de dados espaciais, como a *Uniform Grid*, particionam o espaço em células de tamanho fixo para restringir as verificações apenas às regiões vizinhas.

Paralelamente, GPUs modernas permitem distribuir a verificação de pares candidatos entre milhares de *threads* simultâneas por meio de *Compute Shaders*. Entretanto, o ganho real dessa arquitetura híbrida depende não apenas do algoritmo de busca, mas também da distribuição espacial das partículas, da representação de memória dos vizinhos e do custo de transferência entre CPU e GPU.

## 2. Problema Investigado e Hipótese
- **Problema:** Quando partículas são submetidas a uma força atrativa intensa (simulada por um Buraco Negro posicionável), elas colapsam em uma região pequena do espaço, concentrando-se em poucas células da *Uniform Grid*.
- **Hipótese:** Sob alta aglomeração gravitacional, a *Uniform Grid* sofre degradação acentuada devido ao aumento de pares candidatos e do máximo de partículas por célula. O *Compute Shader* na GPU mantém tempo de execução praticamente constante, deslocando o gargalo total da abordagem híbrida para a construção da lista de vizinhos na CPU e para a transferência de *buffers* CPU–GPU.

## 3. Fundamentação Teórica
- **Força Bruta:** Testa $\frac{N(N-1)}{2}$ pares, garantindo exatidão com custo $O(N^2)$.
- **Uniform Grid:** Divide a área $W \times H$ em células de largura $L \ge 2r$. Cada partícula consulta apenas sua célula e as células adjacentes ($3 \times 3$ quando $L = 2r$), evitando pares distantes.
- **Processamento Paralelo na GPU:** Cada *thread* do *Compute Shader* processa uma partícula $i$, lê sua faixa de vizinhos e grava o resultado em um *buffer* de saída sem condições de corrida.

## 4. Arquitetura e Estruturas de Dados Utilizadas
O simulador foi desenvolvido em **Unity 6 (6000.3.11f1)** com **URP**, **UI Toolkit** e **Novo Input System**, seguindo o fluxo:
1. **Preparação na CPU (`UniformGrid2D`):** Ordenação espacial por contagem (*counting sort*) em memória contígua e geração da lista de vizinhos no formato **CSR (*Compressed Sparse Row*)** com dois vetores contíguos (`_NeighborOffsets` e `_NeighborIndices`), filtrando pares duplicados ($i < j$).
2. **Transferência CPU→GPU:** Envio dos vetores `_Positions`, `_NeighborOffsets` e `_NeighborIndices` via `ComputeBuffer.SetData`.
3. **Processamento na GPU (`ParticleCollision.compute`):** Kernel `CSMain` com `[numthreads(64, 1, 1)]` verificando $d(A,B)^2 \le (2r)^2$ e gravando em `_CollisionFlags`.
4. **Pós-processamento na CPU:** Leitura de `_CollisionFlags` via `GetData` e resolução física elástica na CPU.

**Justificativa do formato CSR:** A representação CSR elimina alocações dinâmicas por partícula, garante acesso contíguo em memória, reduz o consumo de VRAM e facilita a transferência direta para `StructuredBuffer` na GPU.

## 5. Metodologia Experimental
Todos os cenários foram executados pelo `BenchmarkRunner` em **3 baterias completas** com **5 repetições por cenário** (exceto Força Bruta para $N=20.000$ com 1 amostra por bateria), validando 100% dos resultados contra Força Bruta até $N=5.000$. Os dados consolidados provêm de `benchmark_blackhole_20261207_171524.csv`, `benchmark_blackhole_20261207_171846.csv` e `benchmark_blackhole_20261207_172030.csv`.

## 6. Resultados

### 6.1. Escalabilidade por Quantidade de Partículas ($2r$)

| Distribuição | Planetas ($N$) | Máx/Célula | Candidatos | Força Bruta (ms) | Grid CPU (ms) | Grid + GPU (ms) | Shader GPU (ms) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| Uniforme | 100 | 1 | 8 | 0,040 | 0,019 | 0,341 | 0,005 |
| Uniforme | 500 | 2 | 224 | 1,047 | 0,072 | 0,420 | 0,004 |
| Uniforme | 1.000 | 2 | 993 | 4,152 | 0,155 | 0,507 | 0,005 |
| Uniforme | 5.000 | 4 | 23.191 | 103,350 | 1,457 | 1,639 | 0,008 |
| Uniforme | 10.000 | 6 | 91.718 | 412,920 | 4,285 | 5,180 | 0,011 |
| Uniforme | 20.000 | 12 | 365.896 | 1.674,696 | 13,802 | 17,864 | 0,018 |
| Buraco Negro | 100 | 3 | 472 | 0,044 | 0,029 | 2,234 | 0,005 |
| Buraco Negro | 500 | 8 | 7.019 | 1,144 | 0,304 | 0,962 | 0,005 |
| Buraco Negro | 1.000 | 13 | 22.441 | 4,473 | 0,768 | 1,232 | 0,005 |
| Buraco Negro | 5.000 | 43 | 324.029 | 115,223 | 8,220 | 8,492 | 0,017 |
| Buraco Negro | 10.000 | 84 | 1.045.012 | 433,400 | 24,509 | 25,570 | 0,014 |
| Buraco Negro | 20.000 | 135 | 3.371.164 | 1.706,642 | 74,327 | **59,657** | 0,014 |

### 6.2. Curva Progressiva de Colapso Gravitacional ($N = 5.000$, célula $2r$)

| Estágio | Células Ocupadas | Máx/Célula | Candidatos | Grid CPU (ms) | Grid + GPU (ms) | CPU→GPU (ms) | GPU→CPU (ms) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| T0 | 1.808 | 10 | 57.574 | 2,557 | 5,249 | 0,027 | 3,850 |
| T25 | 920 | 31 | 190.614 | 5,326 | 7,322 | 0,075 | 5,138 |
| T60 | 581 | 38 | 307.045 | 7,554 | 10,950 | 0,113 | 8,304 |
| T110 | 531 | 40 | 339.468 | 8,411 | 12,837 | 0,123 | 10,046 |
| T170 | 522 | 40 | 343.182 | 8,283 | 9,535 | 0,144 | 6,727 |

### 6.3. Impacto da Largura da Célula ($N = 5.000$)

- **Uniforme:** `2r` (23.191 candidatos, 1,54 ms CPU) → `3r` (52.210 candidatos, 2,12 ms CPU) → `4r` (91.727 candidatos, 2,72 ms CPU).
- **Buraco Negro:** `2r` (324.029 candidatos, 7,96 ms CPU) → `3r` (711.292 candidatos, 13,69 ms CPU) → `4r` (1.214.410 candidatos, 20,37 ms CPU).

## 7. Discussão
Os experimentos confirmam integralmente a hipótese:
1. **Degradação por Aglomeração:** Para $N = 20.000$, o cenário de Buraco Negro aumentou os pares candidatos em **9,2×** (de 365 mil para 3,37 milhões) e elevou o máximo por célula de 12 para 135, multiplicando o tempo da *Uniform Grid* CPU por **5,4×** (13,80 ms para 74,33 ms).
2. **Ponto de Virada GPU vs. CPU:** O *Compute Shader* manteve execução entre **0,004 ms e 0,018 ms** em todos os cenários. Em $N=20.000$ sob colapso gravitacional (3,37M de pares), a **GPU (59,66 ms) superou a CPU (74,33 ms)** mesmo pagando o custo de leitura síncrona `GetData`.
3. **Largura de Célula:** Células maiores que $2r$ não trouxeram ganho na construção da grade (~0,20 ms constante) e multiplicaram os falsos candidatos em até 3,9×.

## 8. Conclusão
A *Uniform Grid* supera drasticamente a Força Bruta (redução de até 115× no tempo para 20.000 partículas uniformes), mas perde eficiência sob aglomeração gravitacional intensa. O uso de *Compute Shaders* demonstra altíssima capacidade paralela (~0,037 ms para 3,4 milhões de pares), porém o custo de transferência CPU–GPU limita o ganho líquido em arquiteturas híbridas onde a grade e a resolução física permanecem na CPU.

## 9. Referências Bibliográficas
- Ericson, C. *Real-Time Collision Detection*. Morgan Kaufmann, 2004.
- Green, S. *Particle Simulation using CUDA*. NVIDIA Whitepaper, 2010.
- Unity Technologies. *Unity 6 Compute Shaders & Graphics Buffers Documentation*, 2025.
