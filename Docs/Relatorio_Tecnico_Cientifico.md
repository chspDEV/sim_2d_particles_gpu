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
Todos os cenários foram executados pelo `BenchmarkRunner` com **5 repetições por cenário** (exceto Força Bruta para $N=20.000$ com 1 amostra), validando 100% dos resultados contra Força Bruta até $N=5.000$. Os dados completos estão em [`benchmark_blackhole_20261207_162443.csv`](benchmark_blackhole_20261207_162443.csv).

## 6. Resultados

### 6.1. Escalabilidade por Quantidade de Partículas ($2r$)

| Distribuição | Planetas ($N$) | Máx/Célula | Candidatos | Força Bruta (ms) | Grid CPU (ms) | Grid + GPU (ms) | Shader GPU (ms) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| Uniforme | 100 | 1 | 8 | 0,042 | 0,024 | 0,344 | 0,018 |
| Uniforme | 1.000 | 2 | 993 | 4,260 | 0,184 | 0,431 | 0,008 |
| Uniforme | 5.000 | 4 | 23.191 | 105,120 | 1,623 | 1,662 | 0,017 |
| Uniforme | 10.000 | 6 | 91.718 | 423,664 | 4,739 | 8,801 | 0,028 |
| Uniforme | 20.000 | 12 | 365.896 | 1.738,188 | 15,121 | 35,206 | 0,035 |
| Buraco Negro | 100 | 3 | 496 | 0,047 | 0,039 | 9,527 | 0,035 |
| Buraco Negro | 1.000 | 14 | 22.188 | 4,400 | 0,817 | 1,759 | 0,026 |
| Buraco Negro | 5.000 | 38 | 322.975 | 108,115 | 8,410 | 9,839 | 0,059 |
| Buraco Negro | 10.000 | 77 | 1.040.498 | 451,110 | 25,878 | 50,545 | 0,039 |
| Buraco Negro | 20.000 | 172 | 3.402.130 | 1.792,547 | 80,546 | 95,428 | 0,037 |

### 6.2. Curva Progressiva de Colapso Gravitacional ($N = 5.000$, célula $2r$)

| Estágio | Células Ocupadas | Máx/Célula | Candidatos | Grid CPU (ms) | Grid + GPU (ms) | CPU→GPU (ms) | GPU→CPU (ms) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| T0 | 1.797 | 9 | 57.771 | 2,866 | 11,872 | 9,827 | 0,408 |
| T25 | 916 | 33 | 192.455 | 5,981 | 13,999 | 9,550 | 2,045 |
| T60 | 583 | 43 | 309.238 | 8,095 | 16,153 | 9,784 | 3,562 |
| T110 | 530 | 42 | 338.273 | 8,834 | 26,114 | 19,127 | 4,063 |
| T170 | 517 | 39 | 344.252 | 8,814 | 26,367 | 19,517 | 3,921 |

### 6.3. Impacto da Largura da Célula ($N = 5.000$)

- **Uniforme:** `2r` (23.191 candidatos, 1,64 ms CPU) → `3r` (52.210 candidatos, 2,40 ms CPU) → `4r` (91.727 candidatos, 3,01 ms CPU).
- **Buraco Negro:** `2r` (322.975 candidatos, 8,32 ms CPU) → `3r` (703.910 candidatos, 14,46 ms CPU) → `4r` (1.205.698 candidatos, 21,76 ms CPU).

## 7. Discussão
Os experimentos confirmam integralmente a hipótese:
1. **Degradação por Aglomeração:** Para $N = 20.000$, o cenário de Buraco Negro aumentou os pares candidatos em **9,3×** (de 365 mil para 3,40 milhões) e elevou o máximo por célula de 12 para 172, multiplicando o tempo da *Uniform Grid* CPU por **5,3×** (15,12 ms para 80,55 ms).
2. **Gargalo CPU–GPU:** O *Compute Shader* manteve execução entre **0,008 ms e 0,059 ms** em todos os cenários. Contudo, a transferência síncrona (`SetData` + `GetData`) consumiu até **72,6 ms** (para 3,4M de flags em $N=20.000$), tornando a abordagem híbrida mais lenta que a *Uniform Grid* pura na CPU quando a lista de vizinhos cresce demais.
3. **Largura de Célula:** Células maiores que $2r$ não trouxeram ganho na construção da grade (~0,20 ms constante) e multiplicaram os falsos candidatos em até 3,7×.

## 8. Conclusão
A *Uniform Grid* supera drasticamente a Força Bruta (redução de até 115× no tempo para 20.000 partículas uniformes), mas perde eficiência sob aglomeração gravitacional intensa. O uso de *Compute Shaders* demonstra altíssima capacidade paralela (~0,037 ms para 3,4 milhões de pares), porém o custo de transferência CPU–GPU limita o ganho líquido em arquiteturas híbridas onde a grade e a resolução física permanecem na CPU.

## 9. Referências Bibliográficas
- Ericson, C. *Real-Time Collision Detection*. Morgan Kaufmann, 2004.
- Green, S. *Particle Simulation using CUDA*. NVIDIA Whitepaper, 2010.
- Unity Technologies. *Unity 6 Compute Shaders & Graphics Buffers Documentation*, 2025.
