# Inventario y sonido — Escape de la oscuridad

Documento de referencia del **Nivel 1**. Explica cómo funciona el inventario, cómo funciona el
sonido, qué scripts intervienen, dónde se configura cada cosa en la escena y qué se cambió en
esta revisión.

Ruta de la escena: `Assets/Scenes/Level1_House.unity`
Ruta de los scripts: `Assets/Scripts/`
Ruta de los menús de Editor: `Assets/Editor/`

---

## 1. Resumen para el jugador

| Tecla | Acción |
|---|---|
| `E` | Interactuar: recoger, abrir puertas y muebles, entrar/salir de un escondite |
| `F` | Encender/apagar la linterna (solo si se lleva) |
| `1`–`9` o rueda del ratón | Elegir el objeto seleccionado en la barra |
| `G` | Botar el objeto seleccionado (se vuelve a recoger con `E`) |
| `Esc` | Pausa |

La barra de objetos está abajo, en el centro de la pantalla. Solo muestra los objetos que se
llevan; no hay menús, cantidades ni arrastrar.

---

## 2. Inventario

### 2.1 Scripts y responsabilidades

| Qué hace | Script | Dónde está |
|---|---|---|
| Guarda los objetos, dibuja la barra y gestiona `G` | `Assets/Scripts/Interaction/PlayerItems.cs` | Componente `PlayerItems` en el objeto `Player` |
| Marca algo como interactuable con `E` | `Assets/Scripts/Interaction/Interactable.cs` | En cada objeto que se puede usar |
| Busca lo más cercano y muestra «[E] …» | `Assets/Scripts/Interaction/PlayerInteractor.cs` | Objeto `Player` |
| Enciende/apaga la linterna con `F` | `Assets/Scripts/Interaction/FlashlightController.cs` | Hijo `Player/Flashlight` (el `Light`) |
| Elige al azar el mueble que contiene la llave | `Assets/Scripts/Interaction/KeySpawner.cs` | Objeto `KeySpawner` |
| Abre/cierra un mueble y entrega la llave | `Assets/Scripts/Interaction/KeyContainer.cs` | En cada mueble registrado |
| Anima la puerta, el cajón o la puerta del armario | `Assets/Scripts/Interaction/OpenablePart.cs` | Hijos de los muebles |
| Puerta principal con llave | `Assets/Scripts/Interaction/Level1ExitDoor.cs` | Objeto `Door_MainEntrance` |
| Trigger de victoria al salir | `Assets/Scripts/Level/Level1Exit.cs` | Objeto `Level1Exit` |
| Estado compartido de la llave y la huida | `Assets/Scripts/Level/Level1Progress.cs` | Clase estática (no va en ningún objeto) |
| Aviso «Has encontrado la llave» y alerta del monstruo | `Assets/Scripts/Level/Level1KeyObserver.cs` | Objeto `GameFlow` |
| Muestra la linterna en la mano solo si se lleva | `Assets/Scripts/Player/PlayerAnimator.cs` | Objeto `Player` |

### 2.2 Configuración en la escena

#### `Player` → componente `PlayerItems`

Lista `Icons` (una entrada por objeto):

| `itemName` | `icon` | `pickupObject` |
|---|---|---|
| `Linterna` | `Assets/UI/Icons/Icon_Flashlight.png` | `Flashlight_Pickup` |
| `Llave` | `Assets/UI/Icons/Icon_Key.png` | `Key_Pickup` |

Otros valores del componente:

- `slotSize = 48`, `fontSize = 11`
- `dropKey = G`
- `dropDistance = 0.9`

El nombre debe coincidir **exactamente** con el que usan los demás scripts (`Linterna`,
`Llave`). Si se escribe distinto, el objeto se añade a la barra pero la linterna no se enciende
o la puerta no se abre.

#### `Flashlight_Pickup` → `Interactable`

- `promptText`: «Recoger linterna»
- Al pulsar `E` ejecuta, en este orden:
  1. `GameObject.SetActive(false)` sobre sí mismo (desaparece del mundo).
  2. `FlashlightController.Unlock()` (se conserva por compatibilidad; ya no hace nada).
  3. `PlayerItems.Add("Linterna")` (entra en la barra y suena el clic de recogida).

#### `Key_Pickup` → `Interactable`

- `promptText`: «Recoger llave»
- Al pulsar `E`: `SetActive(false)` + `PlayerItems.Add("Llave")`.
- Este objeto existe sobre todo para cuando el jugador **bota** la llave: `KeySpawner` lo
  esconde al empezar y `PlayerItems` lo vuelve a mostrar en el suelo.

#### `KeySpawner` → componente `KeySpawner`

- `containers`: 9 muebles (`KeyContainer`): armarios, cajones y la nevera.
- `keyPickup`: `Key_Pickup`.
- Al empezar (`Start`) hace tres cosas:
  1. Limpia `holdsKey` de todos los contenedores (por si quedó marcado al probar en el Editor).
  2. Se queda solo con los contenedores alcanzables: tienen collider y se puede llegar a ellos
     por el NavMesh desde la posición inicial del jugador.
  3. Elige uno al azar, le pone `holdsKey = true` y esconde `Key_Pickup`.
- Si el NavMesh falta o ningún contenedor pasa el filtro, usa todos los contenedores.

#### Muebles con `KeyContainer`

- `keyItemName`: `Llave`.
- `openPrompt` / `closePrompt`: «Abrir armario», «Abrir cajón», «Abrir nevera», etc.
- `KeyContainer.Search()` los abre o cierra. La **primera** vez que se abre:
  - si `holdsKey` es verdadero, `PlayerItems.Add("Llave")`;
  - si es falso, muestra «No hay nada aquí».

#### `Door_MainEntrance` → puerta de salida

Componentes:

- `Door` (movimiento de bisagra; `openAngle = 90`, `speed = 150`).
- `Level1ExitDoor` con `keyItemName = Llave`, `lockedMessage`, `openMessage` y
  `usedMessage = "Has usado la llave"`.
- `Interactable` cuyo `On Interact` llama a `Level1ExitDoor.Interact()`, **no** a
  `Door.Toggle()`. Así la puerta no se puede abrir sin la llave.

Al interactuar:

1. Si la puerta ya está abierta, muestra «La puerta está abierta».
2. Si no llevas la llave, muestra «Necesitas encontrar la llave».
3. Si la llevas: se abre la puerta, suena el crujido, **la llave se consume**
   (`PlayerItems.Remove("Llave")`) y se muestra «Has usado la llave».

#### `Level1Exit` → trigger de victoria

- Está justo fuera de la puerta principal.
- Solo se activa si `exitDoor.IsOpen` es verdadero. Ya **no** comprueba la llave: la llave se
  gastó al abrir la puerta. Así, botar la llave después de abrir no impide terminar el nivel.
- Al entrar: `Level1Progress.Escaped = true`, mensaje «Has escapado», se congela el nivel y se
  muestra la pantalla de victoria.

#### `GameFlow` → `Level1KeyObserver`

- `keyItemName = Llave`.
- Vigila `PlayerItems`. La primera vez que detecta la llave:
  - muestra «Has encontrado la llave» (una sola vez);
  - llama a `MonsterBrain.SetAlert(true)` y se desactiva.

### 2.3 Flujo completo de la llave

1. `KeySpawner` elige un mueble alcanzable y esconde `Key_Pickup`.
2. El jugador busca con `E` en armarios, cajones y nevera.
3. Al abrir el mueble correcto, `KeyContainer` añade `Llave` y `Level1KeyObserver` avisa.
4. En `Door_MainEntrance`, `E` abre la puerta si se lleva la llave.
5. La llave se elimina del inventario (queda «en la cerradura»).
6. Al cruzar el trigger `Level1Exit` con la puerta abierta, termina el nivel.
7. `Level1Progress.KeyFound` sigue siendo verdadero aunque la llave se haya consumido: sirve
   para que el monstruo permanezca alerta.

### 2.4 Botar y recoger

`G` en `PlayerItems`:

1. Busca la entrada de la barra y su `pickupObject`.
2. Calcula un punto delante del jugador; si hay una pared, lo acerca; después lo baja al suelo
   con un raycast.
3. Quita el objeto de la lista, lo coloca en ese punto, lo activa y reproduce el sonido de caída.
4. El objeto se puede volver a recoger con `E`.

Si un objeto no tiene `pickupObject`, `PlayerItems` escribe un aviso en la consola y no lo bota.

**Limitación corregida:** antes se podía pulsar `G` dentro de un escondite. Ahora
`PlayerItems.Update` sale antes si `PlayerStatus.IsHidden` es verdadero: dentro del armario o la
ducha solo funciona `E` para salir.

### 2.5 Cuándo se oculta la barra

`PlayerItems` se desactiva (y por tanto no dibuja nada) en:

- la pausa (`PauseMenu.FreezeGame`),
- la captura y la pantalla de derrota (`CaptureSequence`),
- la pantalla de victoria (`Level1Exit.Freeze`).

Además, `OnGUI` comprueba `PauseMenu.IsOpen` por seguridad.

### 2.6 Cómo añadir un objeto nuevo

1. Crear el icono en `Assets/UI/Icons/` (PNG, fondo transparente).
2. En `PlayerItems` → `Icons`, añadir una entrada con el mismo nombre que usará el código, el
   icono y, si se quiere poder botar, el objeto del mundo en `pickupObject`.
3. En el `Interactable` del objeto: `PlayerItems.Add("Nombre")` al recoger y
   `SetActive(false)` sobre el objeto.
4. Si el objeto tiene una función propia (como la linterna), crear un script pequeño que
   consulte `PlayerItems.Has("Nombre")`; no duplicar la lógica dentro de `PlayerItems`.
5. Usar el mismo nombre en todos los sitios. Es la causa más habitual de que «no funcione».

---

## 3. Sonido

### 3.1 Arquitectura

No hay `AudioMixer`. Los volúmenes se controlan desde un único script:

**`Assets/Scripts/UI/AudioSettingsController.cs`**, en el objeto `PauseMenu`.

| Control del menú | Qué modifica | Clave `PlayerPrefs` | Por defecto |
|---|---|---|---|
| Volumen general | `AudioListener.volume` | `EscapeDeLaOscuridad.MasterVolume` | 100 |
| Música ambiental | `AudioSource` de `BackgroundMusic` (volumen base 0.2) | `EscapeDeLaOscuridad.MusicVolume` | 100 |
| Efectos y ambiente | `masterVolume` de `AmbientAudio`, `MonsterAudio`, `FearAudio` y `PlayerFootsteps`, más `SfxScale` en los sonidos sueltos | `EscapeDeLaOscuridad.SfxVolume` | 100 |

`AudioSettingsController.SfxScale` es la propiedad que usan todos los sonidos de un solo uso
(susto, clic de reintentar, crujidos, sonidos nuevos de interacción). Se aplica:

- en `Awake` y `Start`, al cargar el nivel;
- al mover cualquier slider, en el acto;
- una vez más un frame después de `Start`, porque `PlayerFootsteps` y `MonsterAudio` pueden
  crearse dinámicamente.

El botón **«Restaurar valores»** de Opciones devuelve a 100 los tres volúmenes y el brillo.

### 3.2 Fuentes de sonido

| Fuente | Script | Objeto de la escena | Qué reproduce |
|---|---|---|---|
| Música | — | `BackgroundMusic` | `Assets/Audio/Horror_Ambient.mp3`, en bucle, volumen base 0.2 |
| Ambiente | `Assets/Scripts/Level/AmbientAudio.cs` | `GameFlow` | Lluvia y zumbido en bucle; crujidos y golpes lejanos cada cierto tiempo |
| Monstruo | `Assets/Scripts/Enemy/MonsterAudio.cs` | `Monster` | Pasos, respiración, gruñidos; se apaga con las paredes |
| Miedo | `Assets/Scripts/Level/FearAudio.cs` | `GameFlow` | Latido, más rápido y fuerte cuanto más cerca está el monstruo |
| Pasos del jugador | `Assets/Scripts/Player/PlayerFootsteps.cs` | Se crea en `Player` al pulsar Play | Pasos al andar, correr o agacharse |
| Oído del jugador | `Assets/Scripts/Level/ListenerRig.cs` | Se crea al pulsar Play | Coloca el `AudioListener` en la cabeza del jugador |
| Sonidos de interacción | `Assets/Scripts/Interaction/InteractionSounds.cs` | No necesita objeto | Puertas, muebles, recogida, caída y linterna |
| Susto y derrota | `Assets/Scripts/UI/CaptureSequence.cs` | `GameFlow` | Grito del jumpscare y clic final |
| Sustos dirigidos | `Assets/Scripts/Enemy/ScareDirector.cs` | `GameFlow` | Crujido al entreabrir una puerta |

Todo lo que no es la música se genera por código en
`Assets/Scripts/Level/ProceduralSounds.cs`: grito, clic, pasos del monstruo, pasos del
jugador, respiración, gruñido, latido, lluvia, zumbido, crujido y golpe. No hay archivos de
audio para ellos.

`ProceduralSounds.PlayAt(clip, posición, volumen, distanciaMáxima)` crea un objeto temporal
con un `AudioSource` 3D, lo reproduce y lo destruye al terminar.

### 3.3 Dónde suena cada interacción (nuevo)

| Acción | Sonido | Se llama desde | Volumen (× `SfxScale`) |
|---|---|---|---|
| Abrir/cerrar una puerta (jugador o monstruo) | Crujido | `Door.Toggle()` y `Door.SetOpen()` | 0.55 |
| Abrir/cerrar armario, cajón o nevera | Golpe seco | `KeyContainer.Search()` | 0.50 |
| Recoger un objeto | Clic | `PlayerItems.Add()` | 0.60 |
| Botar un objeto | Clic | `PlayerItems.DropSelected()` | 0.45 |
| Encender/apagar la linterna | Clic de interruptor | `FlashlightController.Update()` | 0.40 |

`InteractionSounds` no guarda estado ni necesita configuración: cada método reproduce el clip en
la posición indicada y aplica el volumen de efectos guardado.

### 3.4 Pausa y audio

`PauseMenu`:

- guarda `AudioListener.pause` y `Time.timeScale`;
- al abrir la pausa pone `Time.timeScale = 0` y `AudioListener.pause = true`;
- desactiva los scripts de jugador y monstruo (incluidos `PlayerItems`, `MonsterAudio` y
  `ScareDirector`);
- al volver al juego restaura el tiempo, el audio y los componentes.

La barra de objetos no se puede usar durante la pausa porque `PlayerItems` está desactivado.

### 3.5 Objetos que no se ven hasta pulsar Play

Si abres la escena y no encuentras estos componentes, es normal:

- `PlayerFootsteps` se añade al `Player` desde `AmbientAudio.Start()`.
- `ListenerRig` crea el objeto `AudioListenerRig` y desactiva el `AudioListener` de la cámara.
- `MonsterAudio` se añade al monstruo si el menú de Setup no lo hizo.

### 3.6 Detalles y limitaciones

- La música sigue sonando durante el jumpscare; el ambiente (lluvia/zumbido) sí se apaga.
  Es una decisión de mezcla, no un error.
- El slider de efectos no cambia el volumen maestro: primero se aplica el maestro
  (`AudioListener.volume`) y después el de efectos.
- Los clips procedurales se generan la primera vez que se piden y se reutilizan; no consumen
  memoria de archivos.
- El sonido de las puertas también lo oyen cuando las abre el monstruo, lo que ayuda a
  localizarlo detrás de las paredes.

---

## 4. Mapa rápido: dónde está cada cosa en Unity

| Quiero tocar… | Voy a… |
|---|---|
| La barra de objetos, iconos o tecla `G` | `Player` → `PlayerItems` |
| El nombre de la linterna o de la llave | `PlayerItems` → `Icons` y los scripts que usan el nombre |
| Dónde puede aparecer la llave | `KeySpawner` → `Containers` |
| Los textos de abrir/cerrar muebles | Cada `KeyContainer` → `OpenPrompt` / `ClosePrompt` |
| El mensaje de puerta cerrada o «Has usado la llave» | `Door_MainEntrance` → `Level1ExitDoor` |
| El trigger de victoria | `Level1Exit` (posición y tamaño del `BoxCollider`) |
| Volumen general, música o efectos | `PauseMenu` → `AudioSettingsController` y los sliders del `OptionsPanel` |
| La música | Objeto `BackgroundMusic` → `AudioSource` |
| La lluvia, el zumbido y los ruidos de la casa | `GameFlow` → `AmbientAudio` |
| El latido | `GameFlow` → `FearAudio` |
| Los sonidos del monstruo | `Monster` → `MonsterAudio` |
| Los sonidos nuevos de puertas/muebles/objetos | `Assets/Scripts/Interaction/InteractionSounds.cs` |
| El oído del jugador | `Assets/Scripts/Level/ListenerRig.cs` (se crea al pulsar Play) |

---

## 5. Archivos modificados en esta revisión

### Nuevos

- `Assets/Scripts/Interaction/InteractionSounds.cs`
  (+ su `.meta`): sonidos de puertas, muebles, recogida, caída y linterna.

### Modificados

- `Assets/Scripts/Interaction/Door.cs`: crujido en `Toggle()` y `SetOpen()`.
- `Assets/Scripts/Interaction/KeyContainer.cs`: golpe seco al abrir/cerrar muebles.
- `Assets/Scripts/Interaction/PlayerItems.cs`:
  - `G` y el cambio de objeto se ignoran dentro de un escondite;
  - clic al recoger (`Add`);
  - clic al botar (`DropSelected`).
- `Assets/Scripts/Interaction/FlashlightController.cs`: clic al pulsar `F`.
- `Assets/Scripts/Interaction/Level1ExitDoor.cs`: consume la llave y muestra «Has usado la llave».
- `Assets/Scripts/Level/Level1Exit.cs`: ya no exige llevar la llave; solo que la puerta esté abierta.
- `Assets/Editor/SetupLevel1Escape.cs`: el trigger de salida ya no recibe `keyItemName`.
- `Assets/Editor/ValidateLevel1Escape.cs`: se quitó la comprobación de «exit requires the key».

### Eliminado

- `Assets/Horror_Ambient.mp3` y su `.meta`: copia duplicada y sin referencias de la música. La
  que se usa es `Assets/Audio/Horror_Ambient.mp3`.

> La escena conserva en el YAML un campo `keyItemName` en `Level1Exit` de una versión anterior.
> Unity lo ignora al no existir ya en la clase; desaparecerá la próxima vez que guardes la escena.

---

## 6. Pruebas recomendadas en Unity

1. **Abrir el proyecto** y comprobar que no hay errores de compilación en la Console.
2. **Play**:
   - Recoger la linterna con `E`: debe sonar un clic, aparecer el icono y verse la linterna en
     la mano del personaje.
   - Pulsar `F`: la luz se enciende/apaga y suena un clic.
   - Abrir un armario o cajón con `E`: debe sonar un golpe seco (antes era mudo).
   - Buscar la llave: el mensaje «Has encontrado la llave» aparece una sola vez.
   - Pulsar `G` para botar la linterna, comprobar que cae delante, suena, y se puede recoger.
   - Entrar en un armario y pulsar `G` y `1`: no debe cambiar ni botar nada.
   - Abrir la puerta principal con la llave: debe sonar el crujido, la llave desaparece de la
     barra y sale «Has usado la llave».
   - Salir por la puerta: pantalla «Has escapado».
   - Pulsar `Esc`: la barra desaparece, el audio se detiene y los sliders responden.
   - Cerrar el juego y volver a abrirlo: los volúmenes guardados se mantienen.
3. **Console**: no debe aparecer «There are 2 audio listeners» ni avisos de
   `PlayerItems` sin `Pickup Object`.
4. **Tools > Escape > Validate Level 1 Escape**: debe seguir en verde (el validador ya no pide
   la llave en el trigger, pero sí la puerta, el `Level1ExitDoor` y el cableado del `E`).

---

## 7. Estado y siguientes pasos

Con esta revisión quedan cerrados:

- el aviso al usar la llave y el consumo de la llave;
- la imposibilidad de botar objetos dentro de un escondite;
- los sonidos de interacción que faltaban;
- la limpieza del MP3 duplicado.

Sigue pendiente, fuera de este documento:

- transición al Nivel 2 y niveles 2 y 3;
- modelo Low Poly definitivo del protagonista (si no se ha sustituido ya);
- revisar el equilibrio de volúmenes en los altavoces reales del equipo (la mezcla está pensada
  para auriculares);
- quitar el texto de depuración del monstruo antes de entregar.
