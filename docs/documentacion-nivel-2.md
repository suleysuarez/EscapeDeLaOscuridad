# Nivel 2: el bosque

Documento corto para el equipo (y para la defensa oral). Explica qué es el Nivel 2, cómo se
construye, qué sistemas reutiliza del Nivel 1 y qué queda por probar.

## 1. Idea y flujo

El jugador sale de la casa con la linterna y llega a un bosque nocturno. Allí hay una torre de
comunicaciones abandonada con una radio de emergencia, pero le faltan las tres baterías. Las
baterías están: una junto a la fogata, otra en un árbol elevado y la tercera escondida entre
rocas y vegetación. Al instalar las tres baterías y activar la radio, se envía la señal de
emergencia, aparece un helicóptero de rescate y **despierta un tercer monstruo**. Hay que
sobrevivir hasta el aterrizaje y entrar en el claro.

Duración prevista: 8–12 minutos. Sin combate, sin inventario complejo: la barra de objetos del
Nivel 1 basta.

Objetivos que muestra el HUD, en orden:

1. Explora el bosque.
2. Encuentra las tres baterías.
3. Localiza la torre de comunicaciones.
4. Sube a la torre y activa la radio.
5. ¡La señal fue enviada! Dirígete al claro.
6. Sobrevive hasta que llegue el helicóptero.
7. Escapa.

El HUD muestra también el contador `BATERÍAS: X/3`.

## 2. Mapa (~100 × 100 m, reducido ~33% desde 150×150)

| Zona | Posición | Contenido |
|---|---|---|
| Inicio | (0, 0, −45) | El jugador aparece con la linterna |
| Camino | x ≈ 0, de −42 a 12 | Piedras de `path_stone` hasta la torre |
| Fogata | (−25, 0, −4) | Fogata Kenney con llamas (partículas), troncos; batería 1 sobre un tronco |
| Torre de comunicaciones | (0, 0, 12) | Estructura metálica, escalera, plataforma a 10.6 m, radio encima, batería 2 en un árbol cercano |
| Claro | (28, 0, 4) | Círculo de piedras, zona de aterrizaje y trigger de rescate |
| Batería 3 | (36, 0, 14) | Escondida entre rocas y vegetación |
| Monstruo A | (−22, 0, 8) | Zona oeste: fogata y campamento |
| Monstruo B | (8, 0, 30) | Zona norte: árboles y batería 2 |
| Monstruo C | (30, 0, 14) | Zona este: torre y claro; duerme hasta que se usa la radio |

El borde del mapa está cerrado por un anillo de árboles y cuatro muros invisibles, para que ni el
jugador ni los monstruos salgan del NavMesh.

## 3. Cómo construirlo en Unity

Cerrar el modo Play. En orden:

1. **Tools > Escape > Create Reusable Prefabs**  
   Crea `Assets/Prefabs/Player.prefab` y `Assets/Prefabs/Monster.prefab` a partir de los objetos
   reales del Nivel 1. No modifica la escena de la casa.

2. **Tools > Escape > Build Level 2 Forest**  
   Crea/abre `Assets/Scenes/Level2_Forest.unity`, coloca los modelos del Kenney Nature Kit
   (`Assets/Models/Forest`), construye la torre de comunicaciones, el helicóptero, la fogata con
   partículas, ilumina la noche, hornea el NavMesh (`Assets/Navigation/NavMesh_Level2.asset`) y
   añade la escena a Build Settings justo después del Nivel 1.

3. **Tools > Escape > Setup Level 2 Gameplay**  
   Instancia el jugador y los tres monstruos desde los prefabs, crea sus zonas de patrulla, las tres
   baterías, la radio en la torre, el HUD y el rescate, y guarda la escena.

4. **Tools > Escape > Validate Level 2**  
   Comprueba sin jugar: Build Settings, entorno, NavMesh, jugador, tres monstruos con zonas
   distintas, tres baterías, radio, HUD, helicóptero y trigger. Escribe `docs/level2_report.txt`.

Los tres builders son idempotentes: se pueden repetir. `Build Level 2 Forest` y `Setup Level 2
Gameplay` borran cada uno su raíz (`Forest` y `Level2Gameplay`) antes de reconstruirla, así que
hay que ejecutar Setup después de Build.

Si el script nuevo no aparece en Unity, hacer **Assets > Refresh**.

## 4. Escena y objetos

- `Forest`: suelo, árboles, rocas, vegetación, camino, torre de comunicaciones, campamento, claro,
  helicóptero, luz de luna, muros invisibles, marcadores y el `NavMeshSurface`.
- `Level2Gameplay`: cámara principal, jugador, `GameFlow`, tres monstruos con sus zonas,
  tres baterías, radio en la torre y rescate.
- `GameFlow`: `Level2Spawns`, `Level2Objectives`, `NightAtmosphere`, `AmbientAudio`, `FearAudio`,
  `ScareDirector` y `CaptureSequence`.
- `ClimbLinks`: enlaces NavMesh (OffMeshLink) para que los monstruos suban a la torre y a los
  árboles escalables.

Los modelos del Kenney Nature Kit traen materiales embebidos que pueden usar el shader antiguo;
el builder los sustituye por unos pocos materiales URP propios (`Assets/Materials/Level2`,
`Mat_Level2_NatureBark`, `...Leaves`, `...Stone`, etc.). Así el bosque no sale en rosa y el
rendimiento se mantiene bajo.

El jugador empieza en primera persona (igual que el Nivel 1) y puede cambiar con `V`. La cámara
isométrica usa el mismo ángulo y el mismo desplazamiento que la casa.

## 5. Sistemas reutilizados del Nivel 1

- `MonsterBrain`, `MonsterSenses`, `MonsterNavigation`, `MonsterAnimator`, `MonsterAudio`:
  la misma IA para los tres. Cada monstruo tiene su `patrolRoot` y su `debugIndex`.
- `ScareDirector`: elige entre los monstruos que están patrullando; `allowDoorAjar = false`
  porque en el bosque no hay puertas de habitación. Refresca su lista cada 2 s para incluir al
  tercer monstruo cuando despierta.
- `CaptureSequence`: filma al monstruo que atrapa y congela a los otros dos.
- `PauseMenu`: congela al jugador, a los tres monstruos y sus agentes; respeta la pantalla de
  captura y el final. Se añade solo en las escenas de juego y «Salir» vuelve a `MainMenu`.
- `Interactable` + `PlayerInteractor` + `PlayerItems`: las tres baterías y la radio usan `E`;
  `G` sigue botando el objeto seleccionado.
- `Level1Exit`: ahora tiene `nextSceneName` y pasa al bosque con `E` en la pantalla de victoria.
- `ProceduralSounds`: se añadieron `Helicopter()`, `RadioStatic()` y `Beep()`.
- `NightAtmosphere`, `AmbientAudio`, `FearAudio`, `ListenerRig`, `GameReset`.
- `AudioSettingsController`: el volumen de efectos se aplica a todos los `MonsterAudio`, no solo
  al primero, para que los tres monstruos suenen igual.

Cambios de compatibilidad con varios monstruos: `MonsterBrain.StateChanged` informa también del
cerebro que cambió, `Captured` informa del captor, `PlayerStatus.SawBrain` guarda qué monstruo vio
entrar al jugador en un escondite y `HidingSpot` consulta todos los `MonsterSenses`.

## 6. Scripts nuevos

| Script | Función |
|---|---|
| `Level2Progress.cs` | Estado compartido: baterías recogidas (0-3), señal, rescate, radio descubierta |
| `Level2Spawns.cs` | Coloca al jugador y a cada monstruo en su zona, lejos entre sí |
| `Level2Pickup.cs` | Recogida de cada batería; incrementa `BatteriesCollected` |
| `RadioStation.cs` | Requiere 3 baterías, reproduce señal/interferencia, enciende LED, despierta al tercer monstruo, llama al helicóptero |
| `HelicopterSequence.cs` | Vuelo programado, rotores, luces, aterrizaje, trigger y pantalla final |
| `Level2Objectives.cs` | HUD superior central con 7 objetivos y contador BATERÍAS: X/3 |
| `FireLightFlicker.cs` | Parpadeo suave de la luz de la fogata |
| Builders: `CreateReusablePrefabs.cs`, `BuildLevel2Forest.cs`, `SetupLevel2Gameplay.cs`, `ValidateLevel2.cs`. |

## 7. Equilibrio del bosque

- Jugador: anda 4, corre 5.4 (igual que el Nivel 1).
- Linterna: en el bosque se sube a 5.5 de intensidad, 26 m de alcance y 100° de cono (sin sombras
  en tiempo real para cuidar la Intel UHD); el haz visible llega a 9 m. Así se ve el camino sin
  iluminar todo el mapa.
- Monstruos: caminan 2.7; A y B persiguen a 5.4, C a 5.7. Gracia inicial de 12 s y 16 s; C no
  tiene gracia porque despierta cuando ya hay tensión.
- Cada zona tiene 9 puntos de patrulla (antes 7) y esperan menos entre puntos (1.4–3.4 s). Las
  zonas se acercan a los recorridos: la oeste cubre la fogata, la norte el camino y la batería 2,
  y la este la torre y el claro.
- Vista: 14 m en oscuridad y 27 m con linterna; la conciencia sube un poco más rápido que en el
  Nivel 1 (1.0 por segundo).
- Tres zonas, mínimo de 34 m entre jugador y monstruos al empezar y 24 m entre ellos.
- Primer susto a los 35 s; después, el ritmo normal del `ScareDirector`.
- Al activar la radio, los monstruos activos entran en alerta (patrullan más rápido y buscan más).
- Los monstruos pueden subir a la torre y a los árboles preparados mediante `NavMeshOffMeshLink`;
  ningún lugar elevado es completamente seguro.
- El helicóptero tarda unos 11 s en llegar; el HUD cambia a «Sobrevive hasta que llegue el
  helicóptero» a los 14 s. La señal despierta al monstruo C.

## 8. Pruebas

El 13/12/2026 se compiló el proyecto con `dotnet build Assembly-CSharp.csproj` y
`dotnet build Assembly-CSharp-Editor.csproj`: **0 errores** tras los últimos cambios. Unity no se
ha podido arrancar en modo batch (fallo de licencia del cliente de Unity Hub); **no se ha
ejecutado Play Mode ni `Validate Level 2`**. No se puede afirmar todavía que el nivel funcione en
el editor.

Pasos recomendados de prueba (con Unity abierto y el modo Play detenido):

1. Ejecutar los cuatro menús en orden y mirar la Console.
2. Jugar el Nivel 1 hasta la puerta de salida; comprobar que `E` pasa al bosque.
3. En el bosque: recorrer el camino, usar la radio sin baterías (mensaje de falta), recoger las 3
   baterías (fogata, árbol, escondida), volver a la torre, subir y activar la radio.
4. Ver despertar al tercer monstruo (rugido), esperar al helicóptero, entrar en el claro y
   comprobar la pantalla final y `R`.
5. Probar `V`, `F`, `Shift`, `E`, `G` (botar y recoger baterías), pausa y captura.
6. Ver que los monstruos suben a la torre y a los árboles escalables.
7. Vigilar el rendimiento en Intel UHD (árboles, niebla y una sola luz con sombras).

## 9. Pendiente

- Probar en Unity y ajustar posiciones si algún punto queda dentro de un árbol.
- Sonido propio del bosque (viento, búho); ahora reutiliza lluvia, zumbido y crujidos.
- Texto de depuración del monstruo: desactivado en el bosque; quitarlo del Nivel 1 antes de
  entregar.
- El juego queda en dos niveles (casa y bosque); el sótano se descartó.
