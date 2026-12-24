# Escape de la oscuridad --- Contexto del proyecto

## 1. Propósito

Este archivo proporciona el contexto para Claude u otro asistente de
programación. Léelo antes de proponer o realizar cambios. El objetivo es
construir un videojuego universitario pequeño, funcional y alcanzable,
sin ampliar innecesariamente el alcance.

## 2. Concepto

-   **Nombre:** Escape de la oscuridad
-   **Género:** terror, supervivencia y exploración.
-   **Formato:** 2.5D: escenarios y personajes 3D con cámara isométrica
    fija.
-   **Estética:** Low Poly.
-   **Motor:** Unity 6.3 LTS, plantilla Universal 3D (URP).
-   **Lenguaje:** C#.
-   **Plataforma:** Windows.
-   **Modo:** un jugador.
-   **Alcance:** dos niveles cortos (la casa y el bosque).

No es un juego 2D tradicional ni un juego 3D con cámara libre.

## 3. Historia y niveles

### Nivel 1: La casa abandonada

El protagonista despierta después de un accidente automovilístico
durante una noche lluviosa y busca refugio en una casa aislada. Debe
encontrar una linterna y una llave para escapar. Una criatura aparece
dentro de la casa.

Objetivos: - Explorar la casa. - Encontrar y usar la linterna. -
Encontrar la llave. - Evitar a la criatura y salir.

### Nivel 2: El bosque

El protagonista escapa de la casa y llega a un bosque nocturno. Encuentra
una torre de comunicaciones abandonada con una radio de emergencia a la que
le faltan tres baterías. Las baterías están: una junto a una fogata
abandonada, otra en un árbol elevado y la tercera escondida entre rocas y
vegetación. Al instalar las tres baterías y activar la radio se envía la
señal, despierta un tercer monstruo y llega un helicóptero de rescate. Hay
que subir a la torre, enviar la señal y sobrevivir hasta el aterrizaje del
helicóptero y entrar en el claro.

Objetivos: explorar el bosque; encontrar las tres baterías; localizar la
torre; subir a la torre y activar la radio; dirigirse al claro; sobrevivir
a los tres monstruos; llegar al helicóptero.

### Final

Mensaje: **«¡HAS SOBREVIVIDO! La noche terminó. Has logrado escapar».**

## 4. Personajes, objetos y mecánicas

### Protagonista

Hombre joven de apariencia aventurera: cabello castaño oscuro, chaqueta
verde oliva, camiseta oscura, pantalón negro, mochila pequeña y
linterna. Durante el prototipo puede representarse con una cápsula de
Unity y sustituirse después por un modelo Low Poly.

### Criatura

Humanoide alto y delgado (~3.4 m), piel pálida y grisácea, calvo, ojos
negros hundidos, boca abierta, brazos largos con garras. Referencia:
`docs/reference/monster_reference.png`.

Implementada con una máquina de estados en C# y `NavMeshAgent` (ver
sección 5). No usa machine learning.

### Mecánicas

-   `W`, `A`, `S`, `D`: movimiento (relativo a la cámara).
-   `Shift`: correr (x1.35, lo oye el monstruo).
-   `Ctrl izquierdo` (mantener): agacharse (mitad de velocidad, mucho menos
    ruido y más difícil de notar; no se puede correr agachado).
-   `E`: interactuar, abrir puertas y muebles, entrar/salir de escondites.
-   `F`: encender/apagar linterna (solo si se lleva).
-   `1`-`9` o rueda del ratón: elegir objeto de la barra.
-   `G`: botar el objeto seleccionado (se vuelve a recoger con `E`).
-   `V`: alternar primera persona e isométrica (las dos son permanentes).
-   `Enter` o `R` en la pantalla de derrota: reintentar.
-   Linterna del nivel 1: batería ilimitada.
-   Llave (escondida al azar en un mueble): abrirá la salida del nivel 1.
-   Radio del nivel 2: necesita tres baterías (fogata, árbol elevado, escondida); al encenderla
    despierta al tercer monstruo y llama al helicóptero.
-   Tres monstruos en el bosque con la misma IA; el tercero duerme hasta
    que se usa la radio.
-   Escondites: solo en el nivel 1 (3 armarios y la ducha); el bosque no
    tiene escondites.
-   Captura: jumpscare y pantalla «¡TE ATRAPÓ!». El botón «Reintentar»
    reinicia solo el nivel actual.
-   Pausa: `Escape` (reanudar, ayuda, opciones, reiniciar y salir).

Teclas solo del Editor (pruebas): `N` ruido junto al jugador, `C` hacer
que el monstruo «vea» al jugador, `B` provocar un susto, `U I O J K L`
previsualizar las animaciones del monstruo.

No implementar combate, armas ni inventario complejo.

Decisiones del usuario sobre objetos (sustituyen la restricción anterior
solo en estos puntos): barra simple de objetos recogidos en la parte
inferior de la pantalla (`PlayerItems`); la llave aparece en un punto
aleatorio entre varios (estudio, dormitorio, cocina); y se quiere poder
**botar y volver a recoger la linterna**, pero se deja para el final.
Mantener todo simple: sin arrastrar, cantidades ni menús.

## 5. Estado actual del prototipo

Última revisión: Nivel 2 (bosque) implementado, pendiente de probar en
Unity, dic 2026. Rama de trabajo `feat/level2-forest` (sale de
`feat/compact-house-layout`), sin unir todavía.

### 5.1 Cómo se trabaja en Unity

Casi todo se construye con scripts de Editor (menú **Tools > Escape**),
seguros de repetir. Los de la casa y los muebles (`BuildLevel1*`,
`Apply*`) asumen la escena a escala 1: la casa está ahora dentro del
objeto `World` (escala x2), así que **no volver a ejecutarlos sin revisar**.

| Menú | Qué hace |
|---|---|
| Scale House World | agrupa casa, muebles, decoración y suelo bajo `World` (x2) |
| Apply Wall Height (Dollhouse) | paredes sur y oeste bajas; dinteles y ventanas coherentes |
| Build Flashlight Pickup Model / Build Key Pickup (Study) | modelos de la linterna y la llave |
| Setup Random Key Containers | llave al azar en nevera, cajones y armarios (se abren con `E`) |
| Build Interior Doors / Build Window Moonlight | puertas con bisagra y luz de luna (más 2 ventanas en el salón) |
| Remove Porch Roof | quita el techo del porche (ya no se construye) |
| Improve Visual Quality | aniso 16x, MSAA 2x, luz ambiente algo más alta |
| Build Monster (Model) | monta el monstruo desde `tools/monster/generate_monster.py` |
| Build Player (Character) | quita la cápsula del jugador y monta el personaje desde `tools/player/generate_player.py` |
| Setup Monster Navigation | NavMesh (guardado en `Assets/Navigation/`), agente y `MonsterNavigation` |
| Setup Monster Brain | puntos de patrulla y `MonsterBrain` |
| Setup Monster Senses | `PlayerRun`, `PlayerNoise` y `MonsterSenses` |
| Setup Hiding And Capture | escondites, `GameFlow` + `CaptureSequence`, escena en Build Settings |
| Setup Monster Audio And Scares | `MonsterAudio`, `ScareDirector`, `AmbientAudio`, `FearAudio` |
| Setup Flashlight And Night Atmosphere | mejora la linterna existente (haz visible, polvo, balanceo) y activa la niebla suave del nivel |
| Build Main Menu Scene | crea/hornea `Assets/Scenes/MainMenu.unity` y la pone primera en Build Settings |
| Validate Main Menu | comprueba referencias, EventSystem y Build Settings del menú |
| Run Monster Behavior Tests | pruebas automáticas del monstruo (ver 5.4) |
| Create Reusable Prefabs | crea `Assets/Prefabs/Player.prefab` y `Monster.prefab` desde el Nivel 1 (ver 5.7) |
| Build Level 2 Forest | crea/abre `Level2_Forest`, monta el bosque Kenney, la caseta, el helicóptero, la noche y hornea el NavMesh |
| Setup Level 2 Gameplay | coloca jugador, tres monstruos, batería, radio, HUD y rescate; guarda la escena |
| Validate Level 2 | comprueba el Nivel 2 sin jugar y escribe `docs/level2_report.txt` |

Orden del monstruo: Build Monster > Navigation > Brain > Senses > Hiding
And Capture > Audio And Scares. Cambiar el modelo: editar
`tools/monster/generate_monster.py`, ejecutarlo
(`python tools/monster/generate_monster.py --preview imagen.png` dibuja el
resultado sin abrir Unity) y repetir Build Monster.

### 5.2 Hecho y probado por el usuario

-   **Casa** en L (escala x2, `World`), muebles Kenney, texturas
    procedurales, noche oscura, ventanas con luz de luna, 3 puertas con
    bisagra (`E`), paredes sur/oeste bajas (efecto casa de muñecas), sin
    techo del porche.
-   **Jugador**: `PlayerMovement`, `PlayerRun` (`Shift`), `PlayerCrouch`
    (`Ctrl`), pasos con sonido (`PlayerFootsteps`) y ruido para el monstruo
    (`PlayerNoise`). Personaje Low Poly (referencia
    `docs/reference/player_reference.png`): joven de pelo castaño despeinado y
    gesto serio, chaqueta verde oliva con capucha, camiseta oscura, pantalón
    cargo gris oscuro, botas marrones, mochila y linterna en la mano derecha
    (solo aparece en su mano cuando la ha recogido, y desaparece si la suelta
    con `G`; sin ella la mano queda relajada; la lente brilla con `F`).
    Cabeza un 22 % más grande y rostro marcado para que se lea desde la
    cámara; el modelo se escala x1.4 (`ModelScale` en `BuildPlayer.cs`, ~2.5 m)
    sobre un `CharacterController` que no cambia. Animación procedural (`PlayerAnimator`): quieto,
    andar, correr, agacharse, esconderse (entra y sale del armario mientras se
    abren las puertas) y atrapado (plano corto en isométrica antes del corte a
    la cara del monstruo). Mide ~1.8 m dentro del `CharacterController` (2 m),
    que no cambia (2 m); la luz de la linterna está en la lente de la mano,
    apuntando igual.
-   **Cámaras**: isométrica fija y primera persona (`CameraViewSwitch`, `V`).
    `WallOcclusion` está apagado a propósito.
-   **Interacción** (`Interactable` + `PlayerInteractor`, aviso flotante
    «[E] ...») y **barra de objetos** (`PlayerItems`, iconos en
    `Assets/UI/Icons/`, selección y `G`).
-   **Linterna** y **llave** recogibles; la llave está en un mueble al azar
    (`KeySpawner`, `KeyContainer`, `OpenablePart`) y se consume al abrir la
    puerta principal. Sonidos de interacción en `InteractionSounds`
    (puertas, muebles, recogida, caída y linterna). La linterna usa un Spot
    Light real; `FlashlightBeam` añade haz visible, polvo y balanceo, y
    `NightAtmosphere` una niebla suave (ver
    `docs/documentacion-linterna.md`).
-   **Monstruo** (`Assets/Scripts/Enemy/`): modelo Low Poly orgánico y
    animación procedural (`MonsterAnimator`); navegación (`MonsterNavigation`:
    abre puertas, se detiene 0.7 s ante una cerrada, avisa si se atasca);
    cerebro `MonsterBrain` con estados Patrol, Investigate, Chase, Search,
    Capture y Scripted; sentidos `MonsterSenses` (conciencia gradual por
    distancia, campo de visión 110°, 3 rayos, linterna, correr, escondido;
    oído por `NoiseSystem`); escondites `HidingSpot` (rendija de la puerta
    en pantalla); captura `CaptureSequence` (jumpscare, pantalla de derrota
    con la cara del monstruo y botón Reintentar); sonidos procedurales
    (`ProceduralSounds`, `MonsterAudio`, `AmbientAudio`, `FearAudio`,
    `ListenerRig`) y sustos controlados (`ScareDirector`: puerta
    entreabierta, vistazo, vigila, ronda).
-   **Menú principal** (`Assets/Scenes/MainMenu.unity`, primera escena): usa
    como fondo `Assets/UI/MainMenu/MainMenuBackground.png` y botones reales de
    Unity UI encima del arte (JUGAR, OPCIONES, CRÉDITOS, SALIR), con hover,
    sonidos de interfaz y música. Los cuatro botones son de cristal ahumado
    generado por código (`GlassButtonArt` + `MenuGlassButton` + shader
    `Escape/GlassRim`): translúcidos, con grietas, borde desgastado, brillo
    animado y respiración roja en JUGAR. Opciones ajusta música y efectos con
    `AudioSettingsController`; Créditos es texto editable en el Inspector.
    `MainMenuController` + `MainMenuBuilder` construyen la UI y
    `Tools > Escape > Build Main Menu Scene` la hornea. Ver
    `docs/documentacion-menu-principal.md`.
-   `GameReset` restablece tiempo y estado compartido al recargar la escena.

### 5.3 Valores de equilibrio (ajustables en el Inspector)

Jugador: andar 4, correr 5.4, agachado 2. Agachado, los pasos se oyen a un
30 % de distancia y a la mitad de volumen, y el monstruo tarda 1/0.6 veces
más en notarlo. Monstruo: caminar 2.4, investigar 3.0,
buscar 3.5, perseguir 5.6 (arranca al 75 % y llega al 100 % en 0.7 s).
Detección: alcance 12 u en oscuridad y 24 u con linterna; pegado
(< 3.5 u) te nota aunque estés de espaldas; parado se tarda el doble, corriendo
la mitad. Pierde la persecución a los 2.5 s sin verte; busca ~17 s. Sustos:
primero a los ~35-55 s, luego cada 55-95 s, calma de 70 s tras una
persecución, nunca si estás escondido.

### 5.4 Pruebas automáticas (etapa 8)

`Tools > Escape > Run Monster Behavior Tests` (`MonsterBehaviorTests`, solo
en el Editor) corre el monstruo real en Play Mode a tiempo x5 (~4-5 min, no
tocar teclado ni ratón) y escribe `docs/monster_behavior_report.txt`.
Prueba: patrulla (lugares distintos, atascos, rutas), sentidos (tiempo en
notar al jugador por distancia, linterna, espalda, escondido y 8 lugares tras
paredes/puertas), persecución > búsqueda > patrulla, escondites (encuentra al
que vio entrar, en los 4 escondites, y no al que no vio entrar) y una huida
corriendo. **Informe final: 34 correctas, 0 avisos y 0 fallos.** Los 4
escondites se encuentran saliendo siempre del punto más lejano por el camino
real (ducha 17.5 s, armarios 7.7-11.5 s), y no se encuentra al que no se vio
entrar. La ducha fallaba porque el punto del NavMesh más cercano a su centro
es una isla inalcanzable: `MonsterBrain` ahora va primero al escondite que
vio entrar, no se rinde sin abrirlo (hasta +45 s) y lo abre desde un punto
alcanzable de delante o de los lados (`FindApproach`).

### 5.5 Pendiente

-   **Probar el Nivel 2 en Unity** (Play Mode) y ajustar posiciones si
    algún punto queda dentro de un árbol. El código compila y los
    builders están listos, pero la prueba real sigue pendiente.
-   Probar el personaje nuevo en Unity (menú Build Player (Character)): que
    se vea bien, las animaciones, la linterna, agacharse, esconderse, ser
    atrapado y que las pruebas del monstruo sigan saliendo bien.
-   Modelo Low Poly del protagonista (la cápsula basta por ahora).
-   Texto de depuración «Monstruo: ...» arriba a la izquierda
    (`MonsterBrain.showDebug`): quitarlo antes de entregar.

### 5.6 Cosas a tener en cuenta

-   Las escenas `Level1_House` y `Level2_Forest` están en Build Settings
    (hacen falta para Reintentar, para la transición y para exportar).
    `MainMenu` va primera y `Level2_Forest` justo después del Nivel 1.
-   Guardar la escena (Ctrl+S) tras cada menú de Setup: añaden objetos.
-   El aviso de Unity «Could not obtain organization details...» es de
    red/licencia y no afecta al proyecto.
-   Si un script nuevo no aparece en Unity (error `type ... could not be
    found`), usar Assets > Refresh o reimportar el script.
-   Inventario y sonido: ver `docs/documentacion-inventario-y-audio.md`.
    Para la defensa oral, `docs/guion-inventario-y-musica.md` (guion corto con
    scripts, líneas clave y palabras clave).

### 5.7 Nivel 2 (bosque), implementado y rediseñado

Estado: código completo y compilado (`dotnet build` sin errores), pero **sin
probar todavía en Play Mode**. Documentación: `docs/documentacion-nivel-2.md`.

-   **Escena** `Assets/Scenes/Level2_Forest.unity`, después de `Level1_House`
    en Build Settings. Mapa de ~100 × 100 m (reducido ~33% desde 150×150):
    inicio (0, −45), fogata (−25, −4) con batería 1, torre de comunicaciones
    (0, 12) con radio en plataforma y batería 2 en árbol cercano, claro
    (28, 4), batería 3 escondida (36, 14) y tres zonas de patrulla
    (oeste, norte y este).
-   **Bosque** con modelos de `Assets/Models/Forest/` (Kenney Nature Kit):
    árboles, rocas, troncos, hierba, setas, camino de piedras, fogata con
    partículas de llama y humo, claro y círculo de piedras. Los materiales
    embebidos se sustituyen por materiales URP propios
    (`Assets/Materials/Level2`) para que no salgan en rosa.
-   **Caseta eliminada**: no existe en el nivel; sustituida por la torre de
    comunicaciones.
-   **Torre de comunicaciones** (`BuildTower`): estructura metálica con 4
    postes, vigas horizontales, escalera visible, plataforma superior a 10.6 m,
    antenas y radio instalada en la plataforma. Enlaces `NavMeshOffMeshLink`
    (`ClimbLinks`) permiten que los monstruos suban a la torre y a 3 árboles
    escalables.
-   **Prefabs** `Assets/Prefabs/Player.prefab` y `Monster.prefab`, copias de
    los objetos del Nivel 1. El Nivel 1 no se modifica.
-   **Tres monstruos** con la misma IA: `MonsterBrain`, `MonsterSenses`,
    `MonsterNavigation`, `MonsterAnimator` y `MonsterAudio`, cada uno con su
    `patrolRoot`. El tercero empieza inactivo y despierta al usar la radio.
-   **Tres baterías y radio**: `Level2Progress.BatteriesCollected` (0-3),
    `Level2Pickup` recoge cada batería y `RadioStation` en la torre requiere
    las 3 para activar la señal, encender el LED, despertar al tercer
    monstruo y llamar al helicóptero.
-   **HUD** `Level2Objectives`: 7 objetivos en la parte superior central más
    contador `BATERÍAS: X/3`; se oculta en pausa, captura y final.
-   **Helicóptero** `HelicopterSequence`: vuelo programado, rotores, luces,
    aterrizaje, trigger de rescate y pantalla «¡HAS SOBREVIVIDO!». `R` vuelve
    al menú.
-   **Ambientación oscura**: luz ambiental más baja (0.015, 0.018, 0.025),
    luna intensidad 0.2, niebla densidad 0.018, niebla más oscura.
-   **Fogata con llamas reales**: `ParticleSystem` de llamas (naranja/amarillo)
    y humo (gris), luz cálida puntual con parpadeo (`FireLightFlicker`).
-   **Linterna en bosque**: intensidad 5.5, alcance 26 m, cono 100°, sin sombras
    en tiempo real.
-   **Compatibilidad multi-monstruo**: `MonsterBrain.StateChanged` informa del
    cerebro emisor, `Captured` del captor; `CaptureSequence`, `PauseMenu`,
    `ScareDirector`, `FearAudio`, `AmbientAudio` y `AudioSettingsController`
    recorren todos los monstruos.
-   **Transición**: `Level1Exit` tiene `nextSceneName = "Level2_Forest"` y `E`
    continúa; `R` repite el nivel. `GameReset` limpia `Level2Progress`.
-   **Orden de construcción**: Create Reusable Prefabs > Build Level 2 Forest >
    Setup Level 2 Gameplay > Validate Level 2. Los tres builders son
    idempotentes y cada uno borra su raíz (`Forest`, `Level2Gameplay`).

## 6. Estructura del proyecto

``` text
Assets/
├── Scenes/            MainMenu, Level1_House y Level2_Forest
├── Prefabs/           Player.prefab y Monster.prefab (creados desde el Nivel 1)
├── Scripts/
│   ├── Player/        movimiento, correr, ruido, pasos, estado
│   ├── Camera/        cámara isométrica, vista, oclusión de paredes
│   ├── Enemy/         monstruo: cerebro, sentidos, navegación, audio, sustos
│   ├── Interaction/   interacción, objetos, puertas, muebles, escondites,
│   │                  linterna, radio y recogidas del Nivel 2
│   ├── Level/         reinicio, sonidos procedurales, ambiente, oyente,
│   │                  progreso/objetivos/aparición del Nivel 2 y helicóptero
│   ├── UI/            captura, derrota, pausa y opciones
│   └── Testing/       pruebas del monstruo (solo Editor)
├── Editor/            menús Tools > Escape (construcción y Setup)
├── Models/            muebles Kenney, Kenney Nature Kit, monstruo y jugador
├── Materials/  Textures/  UI/  Navigation/  Settings/
docs/                  documentación, incluida la del Nivel 2
docs/reference/        imagen de referencia del monstruo y su render
tools/monster/         generate_monster.py (genera el monstruo)
tools/player/          generate_player.py (genera el personaje)
```

## 7. Límites técnicos del equipo

El equipo del usuario tiene Windows, 16 GB de RAM y GPU integrada Intel
UHD, sin tarjeta gráfica dedicada.

Por tanto: - Mantener Low Poly y texturas pequeñas. - Limitar luces y
sombras en tiempo real. - Evitar HDRP, volumetría y efectos costosos. -
Preferir URP y configuraciones moderadas. - Recomendar cerrar
aplicaciones pesadas si Unity consume demasiada memoria.

## 8. Reglas para modificar el proyecto

1.  Inspeccionar el proyecto real antes de asumir que este documento
    refleja su estado actual.
2.  Primero explicar el plan; después hacer cambios pequeños y
    quirúrgicos.
3.  No crear clases duplicadas. Buscar clases existentes antes de crear
    scripts.
4.  En Unity, el nombre del archivo de un `MonoBehaviour` debe coincidir
    exactamente con el nombre de su clase pública.
5.  Usar la ortografía `Flashlight`, no `Flashligth`.
6.  No agregar paquetes ni dependencias nuevas sin autorización
    explícita.
7.  No borrar ni reemplazar archivos sin revisar sus referencias.
8.  Resolver errores de compilación antes de añadir funcionalidades.
9.  No cambiar configuraciones globales sin explicar el motivo y el
    efecto.
10. No asumir que un checkbox desmarcado significa que el objeto fue
    eliminado. Revisar si un script lo desactiva en `Awake` o `Start`.
11. Mantener los sistemas simples y reutilizables entre niveles.
12. No introducir mecánicas fuera del alcance acordado.
13. No afirmar que algo funciona hasta que haya sido probado.

### Git

Ramas: `main` (estable), `develop` (trabajo) y una rama por tarea
(`feat/...`) que sale de `develop` y vuelve a él con un Pull Request.
Commits en inglés, estilo Conventional Commits (`feat:`, `fix:`, `chore:`,
`docs:`, `test:`...), sin línea de coautor. Solo una rama a la vez debería
tocar la escena `Level1_House.unity` (cambia en cada guardado y los
conflictos son difíciles).

## 9. Preferencias de colaboración

El usuario prefiere: - Respuestas en español. - Guía paso a paso y
concreta, indicando dónde hacer clic en Unity. - Una tarea a la vez,
validando con capturas antes de avanzar. - Explicaciones claras, sin
asumir conocimientos avanzados. - No recibir instrucciones extensas si
el paso actual necesita validación.

Al trabajar con código: - Explicar el problema y el plan. - Hacer el
cambio mínimo necesario. - Indicar los archivos modificados. - Dar pasos
concretos para probar en Unity. - Pedir capturas o resultados de Console
cuando haga falta.

## 10. Próximas prioridades

Actualizar esta lista al terminar cada paso.

1.  [hecho] Interacción, objetos, barra, linterna, llave aleatoria, puertas,
    ventanas, escondites y casa a escala.
2.  [hecho] Monstruo completo: modelo, navegación, cerebro, sentidos,
    persecución y búsqueda, escondites, captura y reintento, sonidos y sustos.
3.  [hecho] Pruebas de comportamiento: 34 correctas, 0 fallos. Unir
    `feat/monster-ai` a `develop` con un Pull Request.
4.  [hecho] Puerta de salida con llave y final del nivel 1.
5.  [hecho] Aparición inicial: jugador fijo en el salón, monstruo aleatorio
    y alejado, distancia mínima y periodo de gracia configurable.
6.  [hecho] Pausa: menú con Escape, ayuda, opciones, reinicio y salida.
7.  [hecho] Nivel 2 (el bosque): prefabs reutilizables, bosque Kenney reducido ~33%,
    tres monstruos, tres baterías, radio en torre, HUD con contador, helicóptero y final.
8.  Probar el Nivel 2 rediseñado en Unity (Play Mode): tercera persona con cuerpo completo,
    primera persona, cambio de cámara, linterna, escalada, 3 baterías, radio bloqueada/activada,
    3 monstruos patrullando y subiendo a la torre/árboles, activación del tercer monstruo,
    helicóptero/final, `R`, pausa y captura. Ejecutar `Validate Level 2` y ajustar lo que falle;
    después unir `feat/level2-forest` a `develop`.
9.  Modelo Low Poly del protagonista.
10. Quitar los textos de depuración y revisar rendimiento en Intel UHD.

No avanzar a nuevas mecánicas mientras existan errores de compilación o
el sistema actual no esté probado.

## 11. Criterio de éxito

El objetivo no es un juego comercial complejo. Se busca un prototipo
universitario coherente, jugable y estable, con dos niveles cortos,
controles comprensibles, estética Low Poly y sistemas sencillos
implementados en Unity con C#.
