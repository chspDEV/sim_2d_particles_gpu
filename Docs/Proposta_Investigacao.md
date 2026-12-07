# Proposta de Investigação Científica

**Título:** Análise do Colapso da *Uniform Grid* por Aglomeração Gravitacional em Simulação 2D de Partículas Acelerada por GPU

## 1. Problema de Pesquisa
Em simulações bidimensionais de partículas, a *Uniform Grid* reduz a complexidade da detecção de colisões de $O(N^2)$ para próximo de $O(N)$ ao restringir a busca às células vizinhas. Contudo, quando forças externas (como um campo gravitacional central) concentram grande parte das partículas em poucas células, a densidade local aumenta abruptamente, elevando o número de pares candidatos e degradando o desempenho da estrutura espacial e da integração CPU–GPU.

## 2. Pergunta de Pesquisa
*Como a aglomeração progressiva de partículas causada por um atrator gravitacional (Buraco Negro) afeta a quantidade de pares candidatos, o tempo de construção da lista de vizinhos na CPU e o desempenho da detecção paralela em Compute Shader na GPU?*

## 3. Hipótese
À medida que o Buraco Negro atrai e concentra os planetas em poucas células da *Uniform Grid*, o número de pares candidatos e o máximo de partículas por célula crescem rapidamente, degradando o tempo total da *Uniform Grid* na CPU em direção ao pior caso $O(N^2)$; enquanto isso, o tempo de execução do *Compute Shader* na GPU permanece praticamente constante, fazendo com que o gargalo da abordagem híbrida se concentre na construção da lista CSR na CPU e na transferência de dados CPU–GPU.

## 4. Variáveis Experimentais
- **Variáveis Independentes (Controladas):**
  - Estratégia de detecção: Força Bruta (CPU), *Uniform Grid* (CPU), *Uniform Grid* + GPU (*Compute Shader*).
  - Quantidade de partículas ($N$): `100`, `500`, `1.000`, `5.000`, `10.000`, `20.000`.
  - Distribuição espacial: `Uniforme`, `Colapso Buraco Negro`, `Agrupada`, `Esparsa`.
  - Largura da célula da *Uniform Grid*: `2r`, `3r`, `4r`.
  - Estágio temporal de colapso ($T_0, T_{25}, T_{60}, T_{110}, T_{170}$ quadros).
- **Variáveis Dependentes (Métricas Observadas):**
  - Quantidade de pares candidatos e colisões efetivas.
  - Células ocupadas e máximo de partículas por célula (`MaxInCell`).
  - Tempos isolados: construção da grade, construção da lista CSR, transferência CPU→GPU, execução do *Compute Shader*, transferência GPU→CPU e tempo total.

## 5. Metodologia
Os experimentos serão executados de forma automatizada no simulador desenvolvido em Unity 6, repetindo cada cenário 5 vezes para cálculo de média e desvio padrão, com validação automática de correção contra a implementação de Força Bruta.
