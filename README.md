# Simulador 2D de Partículas com Detecção de Colisões Acelerada por GPU

Simulador bidimensional interativo desenvolvido em **Unity 6 (6000.3.11f1)** com **URP**, **UI Toolkit**, **Novo Input System** e **Compute Shaders**, projetado para investigar o impacto da aglomeração gravitacional (**Efeito Buraco Negro**) na eficiência da estrutura espacial **Uniform Grid** e no processamento paralelo em GPU.

---

## Tema e Hipótese Científica

- **Problema de Pesquisa:** A *Uniform Grid* reduz a complexidade da detecção de colisões de $O(N^2)$ para próximo de $O(N)$ quando as partículas estão distribuídas uniformemente. Porém, quando um atrator gravitacional concentra milhares de partículas em poucas células, a lista de vizinhos cresce drasticamente.
- **Hipótese Investigada:** *"Sob alta aglomeração gravitacional causada por um Buraco Negro, a concentração de planetas em poucas células da Uniform Grid aumenta exponencialmente o número de pares candidatos e degrada o desempenho da estrutura espacial, enquanto o Compute Shader mantém o tempo de execução paralelo na GPU praticamente constante, deslocando o gargalo para a construção da lista de vizinhos e transferência CPU–GPU."*

---

## Funcionalidades Implementadas

- **3 Estratégias de Detecção de Colisões:**
  1. **Força Bruta (CPU):** Comparação $O(N^2)$ de todos os pares (`i < j`).
  2. **Uniform Grid (CPU):** Grade espacial uniforme com representação de vizinhança em **CSR (*Compressed Sparse Row*)**.
  3. **Uniform Grid + Compute Shader (GPU):** Construção da grade e CSR na CPU, transferência para a GPU via `ComputeBuffer`, detecção paralela em HLSL (`[numthreads(64,1,1)]`) e resolução física na CPU.
- **Buraco Negro Interativo (Posicionável pelo Usuário):**
  - Clique com o **botão direito** (ou ative *"Mover com Clique Esquerdo"*) e arraste pela arena para mover o Buraco Negro em tempo real.
  - Controle completo na HUD (UI Toolkit): quantidade de planetas (`10` a `20.000`), raio, velocidade base, elasticidade, velocidade da simulação (`0.1x` a `3x`), gravidade, velocidade orbital, decaimento, raio do horizonte, raio de atração e modo *"Engolir e Respawnar"*.
- **Debug Visual em Tempo Real:**
  - Grade da *Uniform Grid*, **mapa de calor de densidade** nas células ocupadas, destaque de planetas em colisão, inspeção de vizinhos candidatos (clique esquerdo) e indicador de **Carga de Aglomeração da Grade** (`Estável`, `Alta Densidade`, `Colapso O(N²)`).
- **Benchmark Automatizado:**
  - Executa todos os cenários experimentais (`N = 100..20.000`, distribuições `Uniform`, `BlackHoleCollapse`, `Clustered`, `Sparse`, larguras de célula `2r/3r/4r` e curva temporal de colapso `T0..T170`) com validação automática contra Força Bruta e exportação para CSV.

---

## Resultados Experimentais (Resumo)

Dados extraídos de [`Docs/benchmark_blackhole_20261207_162443.csv`](Docs/benchmark_blackhole_20261207_162443.csv):

| Cenário ($N = 20.000$, célula $2r$) | Máx. por Célula | Pares Candidatos | Força Bruta CPU | Uniform Grid CPU | Uniform Grid + GPU |
| :--- | :---: | :---: | :---: | :---: | :---: |
| **Uniforme** | 12 | 365.896 | 1.738,19 ms | 15,12 ms | 35,21 ms |
| **Colapso Buraco Negro** | 172 | 3.402.130 | 1.792,55 ms | 80,55 ms | 95,43 ms |

- O **Compute Shader** executou em **~0,035 ms** mesmo com **3,4 milhões de pares candidatos**, comprovando o paralelismo massivo da GPU.
- O gargalo da abordagem híbrida CPU–GPU foi a **transferência de dados (`SetData` + `GetData`)** e a **construção da lista CSR na CPU**, superando o tempo do próprio shader.

---

## Como Compilar e Executar

1. Clone o repositório:
   ```bash
   git clone https://github.com/chspDEV/sim_2d_particles_gpu.git
   ```
2. Abra a pasta do projeto no **Unity Hub** com **Unity 6 (`6000.3.11f1`)**.
3. Abra a cena `Assets/Scenes/SampleScene.unity`.
4. Pressione **Play** no Editor (ou gere um build via `File > Build Profiles`).
5. *(Opcional)* Para executar a bateria completa de testes, clique em **Executar Benchmark** no painel esquerdo; o CSV será salvo em `~/.config/unity3d/DefaultCompany/My project/BenchmarkResults/` (Linux) ou `%USERPROFILE%\AppData\LocalLow\DefaultCompany\My project\BenchmarkResults\` (Windows).

---

## Estrutura do Projeto

- `Assets/Scripts/Simulation/` — Núcleo de simulação (`ParticleSimulator2D`, `CollisionEngine`, `UniformGrid2D`, `ParticleRenderer2D`, `BenchmarkRunner`, `ParticleTypes`).
- `Assets/Shaders/` — Compute Shader (`ParticleCollision.compute`) e Shader instanciado URP (`ParticleInstanced.shader`).
- `Assets/UI/` — Interface em UI Toolkit (`SimulatorHUD.uxml`, `SimulatorHUD.uss`, `SimulatorPanelSettings.asset`).
- `Assets/Scripts/UI/` — View passiva da HUD (`SimulatorHUDView`).
- `Docs/` — Proposta de investigação científica, Relatório Técnico-Científico e CSV dos experimentos.
