# Escape de la oscuridad

Videojuego universitario de **terror, supervivencia y exploración** en 2.5D: escenarios y personajes 3D Low Poly vistos con una cámara isométrica fija (y una vista en primera persona opcional). Hecho con **Unity 6.3 LTS (URP)** y **C#**, para Windows y un jugador.

> Despiertas tras un accidente en una noche de lluvia. La única opción es refugiarte en una casa abandonada... y no estás solo.

<p align="center">
  <img src="docs/reference/main_menu_background_with_buttons.png" alt="Menú principal" width="720">
</p>

## Índice

1. [Historia y niveles](#historia-y-niveles)
2. [Controles](#controles)
3. [Mecánicas](#mecánicas)
4. [El monstruo](#el-monstruo)
5. [Arquitectura](#arquitectura)
6. [Estructura del proyecto](#estructura-del-proyecto)
7. [Cómo ejecutarlo](#cómo-ejecutarlo)
8. [Herramientas del Editor](#herramientas-del-editor)
9. [Pruebas](#pruebas)
10. [Estado del proyecto](#estado-del-proyecto)
11. [Flujo de trabajo con Git](#flujo-de-trabajo-con-git)
12. [Documentación](#documentación)

## Historia y niveles

```mermaid
flowchart LR
    A([Menú principal]) --> B[Introducción]
    B --> C[Nivel 1: La casa]
    C -->|Llave + puerta de salida| D[Nivel 2: El bosque]
    D -->|3 baterías + radio + helicóptero| E([¡HAS SOBREVIVIDO!])
    C -.->|Atrapado| F[¡TE ATRAPÓ!]
    D -.->|Atrapado| F
    F -->|Reintentar: solo el nivel actual| C
```

### Nivel 1: La casa abandonada

Explora la casa, encuentra la **linterna** y la **llave** (escondida al azar en un mueble: estudio, dormitorio o cocina), evita a la criatura y sal por la puerta principal. Hay escondites: 3 armarios y la ducha.

### Nivel 2: El bosque

Un bosque nocturno con una torre de comunicaciones abandonada. A la radio le faltan **tres baterías**:

| Batería | Dónde está |
|---|---|
| 1 | Junto a una fogata abandonada |
| 2 | En un árbol elevado |
| 3 | Escondida entre rocas y vegetación |

Con las tres puestas, sube a la torre y activa la radio. Se envía la señal, **despierta un tercer monstruo** y llega un helicóptero: sobrevive hasta que aterrice y llega al claro.

```mermaid
flowchart TD
    S([Inicio]) --> B1[Batería 1: fogata]
    S --> B2[Batería 2: árbol elevado]
    S --> B3[Batería 3: entre rocas]
    B1 --> T{¿3 baterías?}
    B2 --> T
    B3 --> T
    T -->|No| S
    T -->|Sí| R[Subir a la torre y activar la radio]
    R --> M[Despierta el 3.er monstruo]
    R --> H[Llega el helicóptero]
    H --> C[Correr al claro]
    M --> C
    C --> F([¡HAS SOBREVIVIDO!])
```

Final: **«¡HAS SOBREVIVIDO! La noche terminó. Has logrado escapar»**.

## Controles

| Tecla | Acción |
|---|---|
| `W` `A` `S` `D` | Moverse (relativo a la cámara) |
| `Shift` | Correr (x1.35; el monstruo lo oye) |
| `Ctrl` izquierdo (mantener) | Agacharse (más lento y mucho más silencioso) |
| `E` | Interactuar: puertas, muebles, recoger, esconderse |
| `F` | Encender/apagar la linterna (si la llevas) |
| `1`-`9` o rueda del ratón | Elegir objeto de la barra |
| `G` | Botar el objeto seleccionado (se recoge de nuevo con `E`) |
| `V` | Alternar primera persona e isométrica |
| `Esc` | Pausa: reanudar, ayuda, opciones, reiniciar y salir |
| `Enter` / `R` | Reintentar en la pantalla de derrota |

Teclas solo del Editor (pruebas): `N` ruido junto al jugador, `C` el monstruo «ve» al jugador, `B` provoca un susto, `U I O J K L` previsualizan las animaciones del monstruo.

## Mecánicas

- **Sin combate ni armas.** Se sobrevive evitando, escondiéndose y escapando.
- **Barra de objetos** simple en la parte inferior (`PlayerItems`): sin arrastrar, cantidades ni menús.
- **Linterna** con haz visible, polvo y balanceo; batería ilimitada. Ayuda a ver, pero también te delata.
- **Sigilo:** correr hace ruido; agacharse lo reduce; esconderse casi te hace invisible.
- **Captura:** jumpscare y pantalla «¡TE ATRAPÓ!». «Reintentar» reinicia solo el nivel actual.
- **Sustos controlados** (`ScareDirector`): puerta entreabierta, vistazo, vigilancia y ronda. Nunca si estás escondido.

## El monstruo

Humanoide alto y delgado (~3.4 m), piel pálida y grisácea, calvo, ojos negros hundidos y garras largas. Se implementa con una **máquina de estados en C#** y `NavMeshAgent`. **No usa machine learning.**

<p align="center">
  <img src="docs/reference/monster_model_preview.png" alt="Modelo del monstruo" width="360">
  <img src="docs/reference/player_model_preview.png" alt="Modelo del jugador" width="360">
</p>

```mermaid
stateDiagram-v2
    [*] --> Patrol
    Patrol --> Investigate: oye un ruido
    Patrol --> Chase: ve al jugador
    Investigate --> Chase: ve al jugador
    Investigate --> Patrol: no encuentra nada
    Chase --> Capture: alcanza al jugador
    Chase --> Search: pierde de vista 2.5 s
    Search --> Chase: vuelve a verlo
    Search --> Patrol: tras ~17 s
    Capture --> [*]: pantalla de derrota
```

Hay además un estado `Scripted` para los sustos controlados.

**Sentidos** (`MonsterSenses`):

- Conciencia gradual según la distancia, campo de visión de 110° y 3 rayos de visión.
- Alcance de 12 u en oscuridad y 24 u con linterna; a menos de 3.5 u te nota aunque estés de espaldas.
- Parado tarda el doble en notarte; corriendo, la mitad; agachado, más.
- Oído mediante `NoiseSystem`.

**Valores de equilibrio:**

| | Velocidad |
|---|---|
| Jugador: andar / correr / agachado | 4 / 5.4 / 2 |
| Monstruo: patrulla / investigar / buscar / perseguir | 2.4 / 3.0 / 3.5 / 5.6 |

En el bosque hay **tres monstruos con la misma IA**; el tercero duerme hasta que se usa la radio.

## Arquitectura

```mermaid
flowchart TB
    subgraph Jugador
        PM[PlayerMovement] --- PR[PlayerRun]
        PM --- PC[PlayerCrouch]
        PM --- PN[PlayerNoise]
        PM --- PA[PlayerAnimator]
        PI[PlayerInteractor] --- IT[PlayerItems]
    end
    subgraph Monstruo
        MB[MonsterBrain] --- MS[MonsterSenses]
        MB --- MN[MonsterNavigation]
        MB --- MA[MonsterAnimator]
        MB --- MAu[MonsterAudio]
        SD[ScareDirector]
    end
    subgraph Mundo
        INT[Interactable: Door, HidingSpot, KeyContainer, Pickups]
        NS[NoiseSystem]
        L1[Level1Progress / Level1Exit]
        L2[Level2Progress / RadioStation / HelicopterSequence]
    end
    subgraph UI
        CS[CaptureSequence]
        PMenu[PauseMenu]
        MM[MainMenuController]
        OBJ[Level2Objectives]
    end
    PN --> NS --> MS
    PI --> INT
    MB -->|Captured| CS
    INT --> L1
    INT --> L2
    GR[GameReset] -.restablece.-> L1
    GR -.restablece.-> L2
```

Ideas de diseño:

- **Sistemas simples y reutilizables** entre niveles: jugador y monstruo son prefabs (`Assets/Prefabs/`).
- **Eventos** (`MonsterBrain.StateChanged`, `Captured`) para desacoplar la UI, el audio y los sustos del cerebro del monstruo.
- **Sonido procedural** (`ProceduralSounds`): efectos generados por código, sin muchos archivos de audio.
- **Casi todo se construye con scripts de Editor** (`Tools > Escape`), repetibles y sin trabajo manual.

## Estructura del proyecto

```text
Assets/
├── Scenes/            MainMenu, Level1_House y Level2_Forest
├── Prefabs/           Player.prefab y Monster.prefab
├── Scripts/
│   ├── Player/        movimiento, correr, agacharse, ruido, pasos, animación
│   ├── Camera/        cámara isométrica, vista, oclusión de paredes
│   ├── Enemy/         cerebro, sentidos, navegación, audio, sustos
│   ├── Interaction/   puertas, muebles, escondites, linterna, radio, recogidas
│   ├── Level/         reinicio, sonidos, ambiente, progreso del Nivel 1 y 2, helicóptero
│   ├── UI/            captura, derrota, pausa, menú principal, opciones
│   └── Testing/       pruebas del monstruo (solo Editor)
├── Editor/            menús Tools > Escape (construcción y Setup)
├── Models/  Materials/  Textures/  UI/  Audio/  Navigation/  Shaders/
docs/                  documentación, informes y referencias
tools/                 generadores de modelos (monstruo y jugador, en Python)
```

## Cómo ejecutarlo

**Requisitos**

- Windows.
- Unity **6.3 LTS** con la plantilla Universal 3D (URP).
- Equipo modesto: el proyecto está pensado para 16 GB de RAM y GPU integrada Intel UHD.

**Pasos**

1. Clona el repositorio:
   ```bash
   git clone https://github.com/suleysuarez/EscapeDeLaOscuridad.git
   ```
2. Ábrelo desde Unity Hub y espera a que importe los assets.
3. Abre `Assets/Scenes/MainMenu.unity` y pulsa **Play**.
4. Para exportar: `File > Build Profiles`. Las tres escenas (`MainMenu`, `Level1_House`, `Level2_Forest`) deben estar en Build Settings.

> Si un script nuevo no aparece (`type ... could not be found`), usa `Assets > Refresh` o reimporta el script.

## Herramientas del Editor

Casi todo el contenido se genera con scripts, en el menú **Tools > Escape**. Algunos de los más importantes:

| Menú | Qué hace |
|---|---|
| Build Monster (Model) | Monta el monstruo desde `tools/monster/generate_monster.py` |
| Build Player (Character) | Monta el personaje desde `tools/player/generate_player.py` |
| Setup Monster Navigation / Brain / Senses | NavMesh, cerebro y sentidos del monstruo |
| Setup Hiding And Capture | Escondites y secuencia de captura |
| Setup Monster Audio And Scares | Audio, sustos y ambiente |
| Build Main Menu Scene | Crea la escena del menú principal |
| Create Reusable Prefabs | `Player.prefab` y `Monster.prefab` |
| Build Level 2 Forest | Bosque, torre, helicóptero y NavMesh |
| Setup Level 2 Gameplay | Jugador, tres monstruos, baterías, radio y HUD |
| Validate Level 2 | Comprueba el Nivel 2 y escribe `docs/level2_report.txt` |

> Los builders de la casa asumen la escena a escala 1 y la casa ahora está bajo `World` (x2): **no los vuelvas a ejecutar sin revisar**. Tras cada menú de Setup, guarda la escena (`Ctrl+S`).

Orden de construcción del Nivel 2: `Create Reusable Prefabs` → `Build Level 2 Forest` → `Setup Level 2 Gameplay` → `Validate Level 2`.

## Pruebas

`Tools > Escape > Run Monster Behavior Tests` ejecuta el monstruo real en Play Mode a tiempo x5 (~4-5 min; no toques teclado ni ratón) y escribe `docs/monster_behavior_report.txt`.

Cubre patrulla, sentidos (distancia, linterna, espalda, escondido, paredes y puertas), persecución, búsqueda, escondites y huida. Último informe: **34 correctas, 0 avisos, 0 fallos**.

## Estado del proyecto

| Área | Estado |
|---|---|
| Nivel 1: casa, linterna, llave, escondites, salida | Hecho y probado |
| Monstruo: IA, sentidos, captura, sonidos y sustos | Hecho; 34/34 pruebas |
| Menú principal, pausa y opciones | Hecho |
| Personaje Low Poly del jugador | Integrado en `develop`; falta probarlo en Unity |
| Nivel 2: bosque, baterías, radio, helicóptero | Implementado; **pendiente de probar en Play Mode** |
| Limpieza final | Pendiente: quitar el texto de depuración del monstruo y revisar el rendimiento en Intel UHD |

## Flujo de trabajo con Git

- `main`: versión estable.
- `develop`: trabajo en curso.
- `feat/...`: una rama por tarea, que sale de `develop` y vuelve a él con un Pull Request.
- Commits en inglés, estilo [Conventional Commits](https://www.conventionalcommits.org/) (`feat:`, `fix:`, `chore:`, `docs:`, `test:`).
- Solo una rama a la vez debería tocar `Level1_House.unity`: cambia en cada guardado y sus conflictos son difíciles de resolver.

## Documentación

| Documento | Contenido |
|---|---|
| [`CLAUDE.md`](CLAUDE.md) | Contexto completo del proyecto para asistentes de programación |
| [`docs/documentacion-nivel-2.md`](docs/documentacion-nivel-2.md) | Diseño e implementación del Nivel 2 |
| [`docs/documentacion-menu-principal.md`](docs/documentacion-menu-principal.md) | Menú principal |
| [`docs/documentacion-menu-pausa.md`](docs/documentacion-menu-pausa.md) | Menú de pausa |
| [`docs/documentacion-linterna.md`](docs/documentacion-linterna.md) | Linterna y atmósfera nocturna |
| [`docs/documentacion-inventario-y-audio.md`](docs/documentacion-inventario-y-audio.md) | Barra de objetos y audio |
| [`docs/guion-inventario-y-musica.md`](docs/guion-inventario-y-musica.md) | Guion corto para la defensa oral |
| [`docs/monster_behavior_report.txt`](docs/monster_behavior_report.txt) | Informe de las pruebas del monstruo |
| [`docs/level2_report.txt`](docs/level2_report.txt) | Informe de validación del Nivel 2 |

## Créditos

Muebles y naturaleza: [Kenney](https://kenney.nl) (Furniture Kit y Nature Kit). Arbustos: Yughues Free Bushes. El resto de modelos, texturas y sonidos se generan por código o con scripts propios.
