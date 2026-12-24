# Menú principal

Escena `Assets/Scenes/MainMenu.unity`. Es la primera escena de Build Settings.
El menú es independiente del Nivel 1: no toca la lógica del jugador, del
monstruo ni los objetos.

## Qué hay en pantalla

El fondo es la ilustración `Assets/UI/MainMenu/MainMenuBackground.png`
(casa abandonada, luna y el protagonista). **La imagen no tiene botones**: los
cuatro botones son elementos reales de Unity UI colocados sobre la zona oscura
de la derecha. Así hay un único texto y un único `OnClick` por botón.

- **JUGAR** (cristal rojo sangre, el botón más destacado): carga el Nivel 1.
- **OPCIONES**: volumen de música y de efectos/ambiente.
- **CRÉDITOS**: integrantes del equipo (texto editable).
- **SALIR**: `Application.Quit()`. En el Editor detiene el Play Mode.

### Botones de cristal («Dark Glass»)

Los cuatro botones son losas de cristal ahumado generadas por código, no
imágenes fijas: `GlassButtonArt` dibuja en tiempo de ejecución una textura con
alfa (cristal translúcido, grietas, suciedad, borde desgastado y brillo) y un
segundo sprite solo con la luz del contorno. Encima se aplica el shader
`Escape/GlassRim`, que hace viajar un resaltado lento por el borde.

`MenuGlassButton` anima cada botón con tiempo no escalado:

- el panel se ilumina progresivamente al pasar el ratón y se oscurece al pulsar;
- el halo exterior crece y el borde brilla más;
- el conjunto aumenta un poco de tamaño al pasar el ratón y se hunde al pulsar;
- **JUGAR** mantiene además un resplandor rojo que respira en reposo.

La selección con teclado calienta el cristal un poco (36 %) para no confundirla
con el ratón. El botón sigue siendo un único `Button` con su `OnClick`, así que
JUGAR, OPCIONES, CRÉDITOS y SALIR funcionan igual que antes. Los botones de los
paneles (Restaurar, Volver) mantienen el estilo redondeado sencillo.

Encima del arte hay una capa de ambiente generada en tiempo de ejecución:
una sombra suave a la derecha (para que los botones se lean), dos bancos de
niebla que se mueven muy despacio y un viñeteado. No son imágenes animadas:
son texturas de ruido creadas por código y desplazadas con `Update`.

También hay un `EventSystem` y navegación con teclado (`Enter`/espacio para
pulsar y `Esc` para cerrar un panel).

## Scripts

| Archivo | Función |
|---|---|
| `Assets/Scripts/UI/MainMenuController.cs` | Lógica del menú: botones, paneles, volúmenes, música, carga del nivel y salida. Es un singleton: una segunda copia se elimina sola. |
| `Assets/Scripts/UI/MainMenuBuilder.cs` | Construye la jerarquía de UI (canvas, fondo, botones, paneles). Se usa al hornear la escena y **siempre** en `Awake`, así una escena antigua nunca deja botones duplicados. |
| `Assets/Scripts/UI/MenuAtmosphere.cs` | Sombra lateral, niebla y viñeteado procedurales del fondo. |
| `Assets/Scripts/UI/GlassButtonArt.cs` | Genera por código el cristal de los cuatro botones (panel, borde y halo). Se guarda en caché por estilo y tamaño. |
| `Assets/Scripts/UI/MenuGlassButton.cs` | Anima el cristal: hover progresivo, brillo del borde, presión, escala y respiración de JUGAR. |
| `Assets/Shaders/Resources/GlassRim.shader` | Brillo aditivo que recorre el contorno del cristal (`Escape/GlassRim`). |
| `Assets/Scripts/UI/MenuButtonFeedback.cs` | Escala suave de los botones de los paneles al pasar el ratón, pulsar o seleccionar. |
| `Assets/Scripts/UI/MenuPulse.cs` | Pulso lento reutilizable de un `Image` (ya no se usa en el menú: JUGAR lo hace `MenuGlassButton`). |
| `Assets/Scripts/UI/MenuSounds.cs` | Sonidos 2D de interfaz (hover y clic), respetando el volumen de efectos. |
| `Assets/Editor/SetupMainMenu.cs` | Menú **Tools > Escape**: construye la escena y la valida. |

Los volúmenes usan el mismo `AudioSettingsController` y las mismas claves de
`PlayerPrefs` que el menú de pausa, así que lo que se elige aquí se mantiene
en el Nivel 1. La música del menú se llama `BackgroundMusic`, que es el nombre
que `AudioSettingsController` busca para aplicar el volumen de música.

Créditos: por ahora solo aparece **Suley Suárez**. Se cambia sin tocar código
en el Inspector del objeto `MainMenu` (`MainMenuController` → *Credits Text*).

## Cómo probarlo

1. Abrir Unity y esperar a que compile (Console sin errores).
2. **Tools > Escape > Build Main Menu Scene** una vez. Crea/rehace
   `Assets/Scenes/MainMenu.unity`, la deja abierta y la pone primera en
   Build Settings. Guardar con `Ctrl+S` si Unity lo pide.
3. **Tools > Escape > Validate Main Menu** (opcional): debe decir que las
   referencias, el EventSystem y Build Settings están correctos.
4. Play. Comprobar:
   - Se oye la música y el cursor ilumina los botones con un tono suave.
   - Al pasar el ratón, el cristal se ilumina progresivamente, el borde brilla
     más y el botón crece un poco; al pulsar se hunde. **JUGAR** respira en reposo.
   - La niebla del fondo se intuye a través del cristal, pero el texto se lee.
   - Solo hay **cuatro** botones, sin texto repetido sobre el arte.
   - **JUGAR** carga el Nivel 1.
   - **OPCIONES**: mover los sliders cambia la música/efectos al momento y el
     porcentaje se guarda (al volver a entrar sigue igual).
     «Restaurar valores» vuelve a los valores por defecto.
   - **CRÉDITOS** abre el panel y «Volver» (o `Esc`) lo cierra.
   - **SALIR** cierra el juego; en el Editor detiene el Play Mode.
5. En el Nivel 1, `Esc` → **Salir al menú principal** vuelve a `MainMenu`.
   El Nivel 1 no cambia: no se ha modificado ningún script de juego.

## Detalles a tener en cuenta

- `PauseMenu.AutoAdd` ya no añade el menú de pausa en la escena `MainMenu`
  (solo en las de juego). El menú principal tiene su propio `EventSystem`.
- El canvas escala con la resolución (referencia 1920x1080) y el fondo se
  ajusta a un marco 16:9 con bandas negras en pantallas de otra proporción.
- Los botones se colocan con las constantes del principio de
  `MainMenuBuilder.cs` (`PlayCenter`, `OptionsCenter`, `ButtonX`…). Están sobre
  la zona oscurecida de la derecha del arte. Si se cambia la imagen, hay que
  ajustar ahí los centros y tamaños.
- La escena guardada en el repositorio es mínima (solo el controlador). Al
  ejecutar **Build Main Menu Scene** se hornea la jerarquía completa; hasta
  entonces el menú también funciona porque la construye en `Awake`.
- El menú **siempre** se reconstruye en `Awake`: la jerarquía horneada se
  destruye y se crea una nueva. Es lo que evita los botones duplicados o
  desactivados de versiones anteriores.
- Si el audio del menú no suena, comprobar que existe un `AudioListener`
  (la escena horneada crea `MenuCamera` con uno) y que el volumen de música no
  está a 0 % en Opciones.
