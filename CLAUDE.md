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
-   **Alcance:** tres niveles cortos.

No es un juego 2D tradicional ni un juego 3D con cámara libre.

## 3. Historia y niveles

### Nivel 1: La casa abandonada

El protagonista despierta después de un accidente automovilístico
durante una noche lluviosa y busca refugio en una casa aislada. Debe
encontrar una linterna y una llave para escapar. Una criatura aparece
dentro de la casa.

Objetivos: - Explorar la casa. - Encontrar y usar la linterna. -
Encontrar la llave. - Evitar a la criatura y salir.

### Nivel 2: El sótano

Encontrar tres fusibles, activar un generador y desbloquear la salida.
Hay documentos y fotografías de desaparecidos, además de una nota que
insinúa experimentos clandestinos. La criatura es más activa.

### Nivel 3: El bosque

Encontrar tres componentes, reparar una radio en una cabaña y enviar una
señal. Sobrevivir hasta el rescate. Al final aparecen luces y sirenas,
la criatura retrocede y el protagonista es rescatado.

### Final

Mensaje: **«¡HAS SOBREVIVIDO! La noche terminó. Has logrado escapar».**

## 4. Personajes, objetos y mecánicas

### Protagonista

Hombre joven de apariencia aventurera: cabello castaño oscuro, chaqueta
verde oliva, camiseta oscura, pantalón negro, mochila pequeña y
linterna. Durante el prototipo puede representarse con una cápsula de
Unity y sustituirse después por un modelo Low Poly.

### Criatura

Humanoide alto y delgado, piel pálida, sin cabello, ojos oscuros y
brazos/dedos alargados.

Comportamiento planeado: patrullar, investigar ruidos o la última
ubicación conocida del jugador, detectar, perseguir, buscarlo si lo
pierde y capturarlo. Implementar con una máquina de estados en C# y, si
hace falta, `NavMeshAgent`. No se requiere machine learning.

### Mecánicas

-   `W`, `A`, `S`, `D`: movimiento.
-   `Shift`: correr.
-   `E`: interactuar y entrar/salir de escondites.
-   `F`: encender/apagar linterna.
-   `1`-`9` o rueda del ratón: elegir objeto de la barra.
-   `G`: botar el objeto seleccionado (se vuelve a recoger con `E`).
-   Linterna del nivel 1: batería ilimitada.
-   Llave: abre la salida del nivel 1.
-   Tres fusibles: activan el generador del nivel 2.
-   Tres componentes: permiten reparar la radio del nivel 3.
-   Escondites: armarios, debajo de mesas o detrás de muebles.
-   Captura: jumpscare y pantalla «¡TE ATRAPÓ!». El botón «Reintentar»
    reinicia solo el nivel actual.
-   Pausa por implementar.

No implementar combate, armas ni inventario complejo.

Decisiones del usuario sobre objetos (sustituyen la restricción anterior
solo en estos puntos): barra simple de objetos recogidos en la parte
inferior de la pantalla (`PlayerItems`); la llave aparece en un punto
aleatorio entre varios (estudio, dormitorio, cocina); y se quiere poder
**botar y volver a recoger la linterna**, pero se deja para el final.
Mantener todo simple: sin arrastrar, cantidades ni menús.

## 5. Estado actual del prototipo

Última revisión: inspección directa del proyecto (nov 2026).

Hecho y funcionando (probado por el usuario):

-   Escena `Level1_House`: casa en forma de L con paredes, puertas,
    muebles (modelos Kenney), texturas procedurales y decoración.
-   Iluminación nocturna oscura con sombras en la linterna.
-   Jugador provisional (cápsula `Player`) con `PlayerMovement`: WASD
    relativo a la cámara y giro hacia la dirección de movimiento.
-   Cámara a 45° (`CameraFollow`).
-   Interacción con `E`: `Interactable` + `PlayerInteractor`. El aviso
    «[E] texto» flota sobre el objeto y ejecuta un `UnityEvent`.
-   Barra de objetos: `PlayerItems` (en `Player`: `Add`, `Remove`, `Has`).
    Iconos en `Assets/UI/Icons/`; lista `Icons` con nombre, textura y
    `Pickup Object`. Selección con `1`-`9`/rueda, `G` suelta el objeto
    seleccionado.
-   Linterna recogible: `FlashlightController` (en el hijo `Flashlight`
    de `Player`) permite `F` solo si `PlayerItems.Has("Linterna")`.
    `Flashlight_Pickup` con modelo de cilindros
    (`Tools > Escape > Build Flashlight Pickup Model`), ya en la mesa de
    centro del salón.
-   Escala de la casa: `Tools > Escape > Scale House World` agrupa
    `House`, `Furniture`, `Decor` y `Ground` bajo `World` (escala 2.0,
    constante `WorldScale`). OJO: los scripts `BuildLevel1*` asumen
    escala 1 y buscan `House`/`Furniture` en la raíz; no ejecutarlos de
    nuevo sin revisar.
-   `WallOcclusion` (ocultar paredes al acercarse) apagado por petición
    del usuario: casilla desmarcada en `Main Camera`.
-   Llave: `Tools > Escape > Build Key Pickup (Study)` crea `Key_Pickup`
    (modelo y eventos). Sirve también como objeto que reaparece al botar
    la llave.

Pendiente de probar:

-   **Monstruo, etapa 1 (rama `feat/monster-ai`):** modelo orgánico Low
    Poly (cabeza con ojos negros hundidos y boca abierta, torso con
    costillas, brazos largos, manos con garras curvas, piernas flexionadas,
    shorts rasgados, botas) hecho con mallas esculpidas por código.
    Flujo: `python tools/monster/generate_monster.py` (genera
    `Assets/Models/Monster/monster_data.json` y 3 texturas
    `Tex_Monster*.png`; con `--preview archivo.png` dibuja el resultado
    sin abrir Unity) y luego `Tools > Escape > Build Monster (Model)`
    (`BuildMonster.cs`) lo monta sobre las articulaciones que mueve
    `MonsterAnimator` (animación procedural: Idle, Walk, Run, Search,
    React, Capture; en Play las teclas U, I, O, J, K, L las
    previsualizan). Tamaño: `ModelScale` = 1.25 (~3.4 m). Referencia en
    `docs/reference/monster_reference.png`. `LowPolyMonsterCreator.cs`
    (aportado por el usuario) es un generador alternativo con
    primitivas, sin rig; no se usa. Scripts en `Assets/Scripts/Enemy/`.
    Hecho. Siguiente: máquina de estados, sentidos, persecución,
    escondites/captura, sonidos y pruebas.
-   **Monstruo, etapa 2 — navegación (rama `feat/monster-ai`):**
    `Tools > Escape > Setup Monster Navigation` (`SetupMonsterNavigation.cs`)
    hornea un `NavMeshSurface` sobre `World` (colliders físicos; guardado en
    `Assets/Navigation/`), deja fuera el suelo exterior (`Ground`) y las
    hojas de las puertas interiores (`NavMeshModifier`), añade al `Monster`
    `NavMeshAgent` + `MonsterNavigation` (`MoveTo` solo acepta destinos
    alcanzables, abre las puertas de su camino, detecta atascos y anima
    caminar/correr/quieto) y la prueba temporal `MonsterNavTest` (vaga por
    la casa; borrar al tener la máquina de estados) e imprime un informe de
    alcanzabilidad en la Console. Agente por defecto (Humanoid), sin cambiar
    ajustes globales. Velocidades: caminar 2.4, correr 5.6 (jugador 4).
    `Door` ahora tiene `IsOpen`, `SetOpen` y `ClosedCenter`. Volver a
    ejecutar el menú si cambian muebles o paredes.
-   **Monstruo, etapa 3 — máquina de estados (rama `feat/monster-ai`):**
    `Tools > Escape > Setup Monster Brain` (`SetupMonsterBrain.cs`) crea los
    puntos de patrulla (`MonsterPatrol`, componente `MonsterPatrolPoint`)
    sobre el NavMesh, añade `MonsterBrain` al `Monster` (quita la prueba
    temporal `MonsterNavTest`, ya eliminada) y verifica que cada punto es
    alcanzable. `MonsterBrain` (en `Assets/Scripts/Enemy/`) es la FSM:
    Patrol (puntos al azar, prefiere los menos visitados, pausas y
    «observar»), Investigate (reacciona, va al ruido, mira alrededor),
    Chase (corre, repath cada 0.25 s, pasa a Search si pierde al jugador
    2.5 s), Search (última posición conocida + puntos cercanos) y Capture
    (evento estático `MonsterBrain.Captured`; `releaseAfterCapture` lo suelta
    hasta la etapa 6). Los sentidos (etapa 4) lo alimentan con
    `ReportPlayerSeen(pos)` y `HearNoise(pos, volumen)`. Teclas de prueba solo
    en el Editor: N = ruido junto al jugador, C = «ver» al jugador.
-   **Monstruo, etapa 4 — sentidos (rama `feat/monster-ai`):**
    `Tools > Escape > Setup Monster Senses` (`SetupMonsterSenses.cs`) añade
    `PlayerRun` (Shift corre, x1.35 = 5.4, sin tocar `PlayerMovement`) y
    `PlayerNoise` (pasos: andar casi silencioso, correr se oye a 16 u) al
    `Player`, y `MonsterSenses` al `Monster`. Vista con conciencia gradual
    0..1 (distancia, campo de visión 110°, 3 rayos contra paredes, quieto
    x0.5, correr x1.6, linterna x1.4 y alcance 12→24 u, jugador pegado se
    nota aunque esté de espaldas); conciencia > 0.45 investiga el sitio y 1.0
    inicia la persecución, que se mantiene mientras haya línea de visión.
    Oído por `NoiseSystem.Make(pos, volumen, radio)` (puertas, cajones,
    objetos soltados, pasos): solo se oye si la ruta andando no es mucho
    más larga que el radio (las paredes amortiguan). `PlayerStatus` guarda
    si el jugador está escondido (lo usará la etapa 6; escondido casi no se
    le ve). HUD de depuración arriba a la izquierda (conciencia).
-   **Monstruo, etapa 5 — persecución y búsqueda (rama `feat/monster-ai`):**
    mejoras en `MonsterBrain` y `MonsterNavigation` (sin menú nuevo; los
    componentes ya están en la escena). Persecución: apunta a donde irá el
    jugador (`leadTime` 0.5 s), empieza al 75 % de velocidad y llega al 100 %
    en 0.7 s, y `MonsterNavigation.MoveTo(destino, velocidad, margen)` acepta
    un destino aproximado. Puertas: ahora se detiene `doorPause` (0.7 s)
    delante de una puerta cerrada antes de abrirla, así cerrar una puerta
    detrás del jugador le gana tiempo. Búsqueda: 1 s de confusión al perder
    al jugador, luego última posición conocida, hacia donde iba, los
    escondites cercanos (objetos `HideSpot*`; se queda 3-5 s ante cada uno y
    lo abre: si `PlayerStatus.IsHidden` y está dentro, captura) y puntos al
    azar; una persecución larga alarga la búsqueda (hasta +8 s). Velocidades:
    investigar 3.0, buscar 3.5, perseguir 5.6 (jugador corriendo 5.4).
    El HUD muestra parada y tiempo de búsqueda.
-   **Monstruo, etapa 6 — escondites y captura (rama `feat/monster-ai`):**
    `Tools > Escape > Setup Hiding And Capture` (`SetupHidingAndCapture.cs`)
    convierte los objetos `HideSpot*` (3 armarios y la ducha) en escondites
    (`HidingSpot` + `Interactable` «Esconderse» + puertas animadas con
    `OpenablePart`), crea el objeto `GameFlow` con `CaptureSequence` y añade
    la escena a Build Settings (ajuste del proyecto, hace falta para
    Reintentar). Esconderse (E dentro, E fuera): el jugador queda inmóvil,
    invisible, sin linterna y `PlayerStatus` avisa al monstruo; solo si el
    monstruo tenía línea de visión al entrar (`MonsterSawEntering`) revisa ese
    escondite primero al buscar; si no, solo lo encuentra si le toca revisarlo.
    Captura (`MonsterBrain.Captured`): el jugador se congela, una cámara
    se lanza contra la cara del monstruo temblando con un destello (jumpscare
    de 1.4 s) y aparece «¡TE ATRAPÓ!» con el botón «Reintentar», que recarga
    solo el nivel actual. `GameReset` restablece el estado compartido (tiempo,
    escondido) en cada carga de escena. `releaseAfterCapture` queda en false.
    Se quitó el texto de «Conciencia» de `MonsterSenses`.
    **Rediseño de la captura:** `CaptureSequence` (ya existente) ahora hace
    primero el jumpscare (corte a los ojos del jugador, el monstruo se lanza
    a la cámara en 0.24 s con la cara llenando la pantalla, destello, chillido
    procedural `ProceduralSounds.Scare()`, temblor corto, parpadeo y barras de
    distorsión, y luego la pantalla se oscurece poco a poco) y después la
    pantalla de derrota: la cara del monstruo a la derecha, iluminada de lado
    (media cara en sombra) por una cámara que se desliza, a la izquierda
    «¡TE ATRAPÓ!» (blanco envejecido con sombra rojo oscuro, fuente
    «Chiller» si está instalada) y el botón «Reintentar» (gris carbón/rojizo,
    hover, pulsado con destello rojo y fundido, sonido), con viñeta y
    manchas/goteos de sangre sutiles (texturas pequeñas hechas por código).
    Enter o R también reintentan. **Escondido:** `HidingSpot` oscurece la
    pantalla dejando solo una rendija vertical que «respira» (la grieta entre
    las puertas) y un aviso «[E] salir», para que se note que estás dentro.
-   **Monstruo, etapa 7 — sonidos y sustos (rama `feat/monster-ai`):**
    `Tools > Escape > Setup Monster Audio And Scares`
    (`SetupMonsterAudioAndScares.cs`) añade `MonsterAudio` al `Monster` y
    `ScareDirector`, `AmbientAudio` y `FearAudio` a `GameFlow`, y comprueba
    AudioListener, puntos de patrulla y puertas. Todos los sonidos son
    procedurales (`ProceduralSounds`: chillido, clic, pasos x3, respiración,
    gruñido, latido, lluvia, zumbido, crujido, golpe sordo; sin paquetes),
    volumen moderado (`masterVolume` 0.8 en cada componente).
    `MonsterAudio`: pasos 3D (más rápidos al correr), respiración que se oye
    cerca (más al cazar), gruñido fuerte al empezar la persecución, gruñido
    corto al investigar y ocasional al patrullar; las paredes lo amortiguan
    (filtro paso bajo). `AmbientAudio`: lluvia, zumbido de la casa, crujidos y
    golpes a 12-28 u del jugador (solo ambiente, el monstruo no los oye).
    `FearAudio`: latido que acelera y sube con la cercanía y el estado del
    monstruo (escondido con el monstruo cerca, máximo).
    `ScareDirector` (no teletransporta ni hace trampa; pide al monstruo real
    que vaya a un sitio con el nuevo estado `Scripted` de `MonsterBrain`):
    «Puerta entreabierta» (se queda detrás de la puerta de dormitorio,
    estudio o baño, que `Door.SetAjar` deja abierta una rendija; emboscada si
    te acercas), «Vistazo» (aparece al fondo y desaparece tras verlo 1.6 s,
    patrullando lejos 25 s), «Vigila» (quieto en una habitación oscura,
    emboscada a menos de 6.5 u) y «Ronda» (1 min rondando cerca sin mostrarse).
    Reglas: primer susto a los ~35-55 s, 55-95 s entre sustos, 70 s de calma
    tras una persecución, nunca si estás escondido, nunca dos iguales
    seguidos, máx. 26 s por susto, y cualquier persecución, ruido o captura lo
    cancela. `MonsterBrain.StateChanged` avisa de los cambios de estado. En el
    Editor, B provoca un susto al instante; los sustos se anotan en la Console
    con `[Susto]`.
    **Corrección del audio:** el `AudioListener` de la cámara se desactiva y
    se crea `ListenerRig` (en `AmbientAudio.Start`) en la cabeza del jugador,
    girado como la cámara, porque en la vista isométrica la cámara está a ~20
    u y los sonidos 3D del monstruo llegaban casi mudos. `PlayerFootsteps`
    (también creado por `AmbientAudio`) da sonido a los pasos del jugador
    (suaves al andar, más fuertes y rápidos al correr). Respiración y pasos del
    monstruo más fuertes y zona de volumen completo más ancha (6 u).
-   **Monstruo, etapa 8 — pruebas de comportamiento (rama `feat/monster-ai`):**
    `Tools > Escape > Run Monster Behavior Tests` (`RunMonsterBehaviorTests.cs`
    + `Assets/Scripts/Testing/MonsterBehaviorTests.cs`, solo existe en el
    Editor) entra en Play Mode, acelera el tiempo x5 y prueba con el monstruo
    real: 1) patrulla (lugares distintos, ruta variada, atascos), 2) sentidos
    (tiempo en notar al jugador quieto a distintas distancias, con y sin
    linterna, de espaldas, escondido y tras una pared), 3) persecución →
    búsqueda → patrulla, 4) escondites (encuentra al que vio entrar y NO al que
    no vio entrar) y 5) huida corriendo con el monstruo 8 m detrás. Escribe el
    informe en la Console y en `docs/monster_behavior_report.txt` ([ok] / [WARN]
    / [FAIL]). No tocar teclado ni ratón mientras corre (~3-4 min).
    `MonsterBrain.ResetToPatrol()` y `MonsterSenses.ResetAwareness()` existen
    solo para estas pruebas.
-   **Calidad visual:** `Tools > Escape > Improve Visual Quality`
    (`ImproveVisualQuality.cs`): aniso 16x y trilineal en `Assets/Textures`,
    MSAA 2x en el asset URP activo (cambio global, para quitar el
    parpadeo de bordes lejanos) y luz ambiente algo más alta
    (`AmbientColor`, también en `ApplyNightLighting`). FOV de primera
    persona 62. Ratón de primera persona: usa el Input System si hay
    ratón, clic para capturarlo, flechas como alternativa.

-   **Dos vistas de cámara (permanente, a petición del usuario):**
    `CameraViewSwitch.cs` (en `Assets/Scripts/Camera/`) se añade solo a
    `Main Camera` al pulsar Play. `V` alterna entre primera persona
    (ratón para mirar, cápsula oculta, linterna hacia donde se mira) y la
    cámara isométrica fija, que se restaura igual. Arranca en primera
    persona (`Start In First Person`). La cámara isométrica sigue siendo
    la base del diseño del juego.
-   **Techo del porche eliminado:** `Tools > Escape > Remove Porch Roof`
    borra `Porch_Roof`; `BuildLevel1House.cs` ya no lo crea.
-   **Ventanas:** brillo azul más fuerte en el cristal y dos ventanas
    nuevas en la pared norte del salón (`Build Window Moonlight`).
-   **Luz de luna en las ventanas:** `Tools > Escape > Build Window
    Moonlight` añade a cada `Window` una luz Spot azul tenue sin sombras
    (hijo `Moonlight`) y más brillo en el cristal. Si se reconstruye el
    Decor, volver a ejecutarlo. Cuidado con el límite de luces por objeto
    de URP (hay lámparas, TV y linterna además).
-   **Puertas interiores:** `Tools > Escape > Build Interior Doors` crea
    `Door_Bedroom`, `Door_Study` y `Door_Bathroom` en el grupo `Doors`
    (script `Door` + `Interactable`, `E` abre/cierra, hoja con colisión).
    Los huecos del pasillo y la cocina siguen abiertos; la entrada se
    reserva para la puerta de salida con llave.

-   **Paredes de casa de muñecas:** `Tools > Escape > Apply Wall Height
    (Dollhouse)` (`ApplyWallCutaway.cs`) dibuja bajas (0.5 de 3, ~1 m
    reales) solo las paredes sur (`Wall_Front_*`) y oeste (`Wall_West_*`);
    las interiores y las del norte/este quedan completas (el usuario
    probó bajarlas todas y prefirió dejarlas como estaban). La pared
    completa sigue como sombra invisible y mantiene su colisión. Se
    ocultan solo los dinteles de paredes bajas y se apagan las ventanas
    sobre paredes bajas (las demás se encienden). Para bajar más paredes,
    añadir su prefijo a `LowWallPrefixes`.
-   **Llave aleatoria en muebles:** `Tools > Escape > Setup Random Key
    Containers` añade `Interactable` + `KeyContainer` a nevera, cajones y
    armarios (no a los `HideSpot_*`, reservados para esconderse) y crea
    `KeySpawner`. Al empezar, elige un mueble al azar. `E` abre y cierra
    el mueble (`OpenablePart` anima las piezas `door*`/`drawer*` del
    modelo: puertas giran sobre su borde exterior, cajones se deslizan);
    la primera vez que se abre se descubre si tiene la llave, que pasa
    directo a la barra (`PlayerInteractor.ShowMessage` muestra «No hay
    nada aquí»). Volver a ejecutar el menú tras cambios en los muebles.
-   Llave más grande (`PickupScale` = 5), aviso sobre el objeto y soltar
    objetos con selección.

Pendiente de hacer: puerta de salida, llave aleatoria, criatura,
captura/reintento, pausa, niveles 2 y 3, modelo Low Poly del protagonista
(la cápsula basta por ahora).

## 6. Estructura prevista

``` text
Assets/
├── Scenes/
├── Scripts/
│   ├── Player/
│   ├── Camera/
│   ├── Enemy/
│   ├── Interaction/
│   ├── Level/
│   └── UI/
├── Materials/
├── Models/
├── Prefabs/
├── Textures/
├── Audio/
├── Animations/
└── UI/
```

No es necesario crear todas las subcarpetas desde el principio. Crear
cada una cuando se necesite.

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

1.  [hecho] Sistema de interacción con `E`.
2.  [hecho] Linterna como objeto recogible (falta ubicación/modelo final).
3.  [en curso] Barra de objetos en pantalla (`PlayerItems`).
4.  [en curso] Llave en el estudio; aparece en la barra al recogerla.
5.  [en curso] Llave aleatoria escondida en muebles (`KeySpawner`).
6.  Puerta de salida que solo abre con la llave (entrada, `z = -6`).
7.  Incorporar la criatura y su IA básica (máquina de estados).
8.  Implementar captura, reintento y transición de nivel.
9.  Pausa.
10. Reutilizar sistemas en los niveles 2 y 3.
11. [en curso] Botar y recoger la linterna (adelantado por el usuario).
12. Modelo Low Poly del protagonista y la criatura.

No avanzar a nuevas mecánicas mientras existan errores de compilación o
el sistema actual no esté probado.

## 11. Criterio de éxito

El objetivo no es un juego comercial complejo. Se busca un prototipo
universitario coherente, jugable y estable, con tres niveles cortos,
controles comprensibles, estética Low Poly y sistemas sencillos
implementados en Unity con C#.
