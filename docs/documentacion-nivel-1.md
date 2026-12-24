# Nivel 1: La casa abandonada

Primer nivel del juego (`Assets/Scenes/Level1_House.unity`). El protagonista despierta tras un accidente en una noche de lluvia y se refugia en una casa aislada. Una criatura vive dentro. Debe **encontrar la llave** escondida en un mueble, **abrir la puerta principal** y salir hacia el bosque (Nivel 2).

## Objetivo y recorrido

```mermaid
flowchart TD
    A([Aparece en el salón]) --> B[Explorar la casa]
    B --> C[Recoger la linterna]
    B --> D[Abrir muebles con E]
    D --> E{¿Tiene la llave?}
    E -->|No| D
    E -->|Sí| F[Llave en la barra de objetos]
    F --> G[Monstruo en alerta cerca de la entrada]
    F --> H[Usar la llave en la puerta principal]
    H --> I[Puerta abierta: la llave se consume]
    I --> J[Cruzar la puerta]
    J --> K([Has escapado → Nivel 2])
    B -.->|Monstruo te ve| L[Persecución]
    L -->|Escondite o huida| B
    L -.->|Te atrapa| M[¡TE ATRAPÓ! → Reintentar]
```

El mensaje superior del juego cambia según el avance (`Level1KeyObserver`):

| Situación | Objetivo mostrado |
|---|---|
| Sin llave | «Encuentra la llave: está escondida en uno de los muebles.» |
| Con la llave | «Usa la llave en la puerta principal.» |
| Soltó la llave | «Recupera la llave y úsala en la puerta principal.» |
| Puerta abierta | «Sal por la puerta abierta para llegar al bosque.» |

## La casa

- Planta en **L**, compacta para acortar los recorridos. Todo está agrupado bajo el objeto `World`, a escala x2.
- Muebles Kenney, texturas procedurales, noche oscura y ventanas con luz de luna.
- Tres puertas interiores con bisagra (`E`).
- Las paredes sur y oeste son bajas (efecto casa de muñecas) para ver el interior desde la cámara isométrica.
- Sin techo en el porche.

> Los builders de la casa (`BuildLevel1*`, `Apply*`) asumen la escena a escala 1. Con la casa dentro de `World` (x2), **no se deben volver a ejecutar sin revisar**.

## Aparición inicial (`Level1Spawns`)

Se ejecuta antes que la navegación del monstruo, para que ambos estén colocados desde el primer fotograma.

| Elemento | Dónde aparece |
|---|---|
| Jugador | Punto fijo del salón (`playerSpawnPoint`) |
| Monstruo | Punto aleatorio entre varios (`monsterSpawnPoints`), alcanzable por el NavMesh y a **al menos 18 u** del jugador |

- Si ningún punto cumple la distancia mínima, usa el más lejano.
- Evita repetir el mismo punto dos reintentos seguidos.
- No crea otra IA: el `MonsterBrain` empieza en Patrulla y decide todo.

## Objetos

### Linterna

Se recoge del suelo y se enciende o apaga con `F`. Batería ilimitada. Se puede botar con `G` y volver a recoger con `E`. Tiene un haz visible, polvo en el aire y balanceo (`FlashlightBeam`). Ver [`documentacion-linterna.md`](documentacion-linterna.md).

### Llave aleatoria

```mermaid
sequenceDiagram
    participant KS as KeySpawner
    participant KC as KeyContainer (mueble)
    participant P as Jugador
    participant KO as Level1KeyObserver
    participant M as MonsterBrain
    KS->>KS: Filtra muebles alcanzables por el NavMesh
    KS->>KC: Elige uno al azar (holdsKey = true)
    P->>KC: E: abrir
    KC->>P: Añade «Llave» a PlayerItems
    KO->>KO: Detecta la llave (una sola vez)
    KO->>P: Mensaje «Has encontrado la llave»
    KO->>M: SetAlert(true) + preferir patrullar junto a la entrada
```

- **`KeySpawner`** elige al empezar un `KeyContainer` al azar entre los que tienen ruta real por el NavMesh desde el jugador, de modo que la llave nunca queda detrás de una pared.
- **`KeyContainer`**: neveras, cajones y armarios que se abren y cierran con `E` (`OpenablePart`) y hacen ruido que oye el monstruo. Solo el elegido contiene la llave.
- **`Key_Pickup`** queda oculto al empezar y reaparece si el jugador suelta la llave.
- **`Level1KeyObserver`**: al coger la llave por primera vez muestra el mensaje y pone al monstruo en alerta; durante ~75 s prefiere patrullar cerca de la puerta principal.

### Barra de objetos

`PlayerItems`: barra simple en la parte inferior con iconos (`Assets/UI/Icons/`). Se elige con `1`-`9` o la rueda del ratón, y `G` suelta el objeto seleccionado. Ver [`documentacion-inventario-y-audio.md`](documentacion-inventario-y-audio.md).

## Puerta de salida

`Level1ExitDoor` usa la misma puerta con bisagra (`Door`), pero **no se abre sin la llave**.

| Situación al pulsar `E` | Resultado |
|---|---|
| Sin llave | «Necesitas encontrar la llave» |
| Con llave | La puerta se abre, **la llave se consume** y se oye un ruido fuerte (radio 12 u) que atrae al monstruo |
| Ya abierta | «La puerta está abierta» |

Al abrirla se despeja el paso (se desactiva el collider de la hoja y cualquier collider sólido sobrante en la abertura), se coloca al jugador alineado con el hueco y la vista se orienta hacia fuera para que `W` lo lleve en línea recta.

## Salida del nivel (`Level1Exit`)

Un trigger justo fuera de la puerta. Solo se activa si:

1. La puerta está realmente abierta.
2. El centro del jugador ya cruzó el plano de la pared (no basta con tocar el trigger desde dentro).

Entonces: se congela al jugador y al monstruo, aparece **«Has escapado · Nivel 1 completado»**, la pantalla se funde a negro y se carga `Level2_Forest`. Con `R` se repite el nivel.

## Escondites

`HidingSpot` en **3 armarios y la ducha**. `E` entra y `E` sale.

- Escondido: no puedes moverte, eres invisible y la linterna se apaga.
- La pantalla se oscurece salvo una **rendija** por la que ves la habitación.
- El monstruo casi no puede verte ni oírte (`PlayerStatus.IsHidden`).
- Si el monstruo **te vio entrar**, sabe dónde estás: va a ese escondite y lo abre. Si **no te vio**, solo te encuentra si por casualidad busca ahí.
- Los sustos controlados nunca ocurren con el jugador escondido.

## El monstruo en el Nivel 1

Una sola criatura con la IA común (Patrulla, Investigar, Perseguir, Buscar y Capturar). Detalles y valores de equilibrio en el [README](../README.md#el-monstruo).

Particularidades del nivel:

- Abre puertas, pero se detiene unos 0.7 s ante una cerrada.
- Reacciona al ruido de muebles (radio 7 u) y de la puerta principal (radio 12 u).
- Sustos controlados (`ScareDirector`): primero a los ~35-55 s, luego cada 55-95 s, con una calma de 70 s tras una persecución.

## Estado compartido y reinicio

- `Level1Progress` (clase estática): `KeyFound`, `DoorUnlocked` y `Escaped`. Lo leen la puerta, el observador y el trigger de salida.
- `GameReset` lo restablece, junto con el tiempo y el resto del estado compartido, al recargar la escena.
- Tras una captura, **Reintentar** (`Enter` o `R`) reinicia solo este nivel: la llave vuelve a esconderse y el monstruo reaparece en otro punto.

## Scripts del nivel

| Script | Función |
|---|---|
| `Level/Level1Spawns` | Aparición del jugador y del monstruo |
| `Interaction/KeySpawner` | Elige el mueble que guarda la llave |
| `Interaction/KeyContainer` | Mueble que se abre y puede contener la llave |
| `Interaction/OpenablePart` | Puertas y cajones animados |
| `Level/Level1KeyObserver` | Mensaje, alerta del monstruo y objetivo en pantalla |
| `Interaction/Level1ExitDoor` | Puerta principal bloqueada por la llave |
| `Level/Level1Exit` | Trigger de salida, fundido y paso al Nivel 2 |
| `Level/Level1Progress` | Estado compartido del nivel |
| `Interaction/HidingSpot` | Armarios y ducha como escondites |
| `Interaction/Door` | Puertas con bisagra |

## Menús del Editor relacionados

| Menú (`Tools > Escape`) | Qué hace |
|---|---|
| Setup Level 1 Escape | Monta puerta de salida, trigger, puntos de aparición y observador de la llave |
| Validate Level 1 Escape | Comprueba el flujo de escape sin jugar |
| Setup Random Key Containers | Llave al azar en nevera, cajones y armarios |
| Setup Hiding And Capture | Escondites y secuencia de captura |

Tras cada menú de Setup, guarda la escena (`Ctrl+S`).

## Tecla de prueba

En el Editor y en builds de desarrollo, `F6` añade la llave al inventario para probar la puerta sin buscarla.
