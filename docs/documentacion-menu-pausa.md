# Documentación del Sistema de Menús — Escape de la oscuridad

Este documento explica cómo se construyó, diseñó e integró el sistema completo de menús de **Escape de la oscuridad** (**Pausa**, **Ayuda**, **Opciones**, tipografía SDF y controles de audio y brillo).

---

## 1. Arquitectura general y archivos

El sistema está dividido por responsabilidades para que la lógica del juego, la construcción de la interfaz, los controladores de audio/brillo y la automatización del Editor permanezcan separados:

| Archivo | Responsabilidad |
|---|---|
| `Assets/Scripts/UI/PauseMenu.cs` | Máquina de estados (`Playing`, `Pause`, `Help`, `Options`), tecla `Escape`, congelación/restauración de jugador y monstruo, `Time.timeScale`, `AudioListener.pause`, transiciones `CanvasGroup` y enlaces `OnClick` / sliders. |
| `Assets/Scripts/UI/PauseMenuBuilder.cs` | Construcción procedural de `MenuCanvas`, `Backdrop`, `PausePanel`, `HelpPanel` y `OptionsPanel` con componentes nativos de Unity UI y TextMeshPro. |
| `Assets/Scripts/UI/AudioSettingsController.cs` | Control independiente de Volumen General, Música Ambiental (`BackgroundMusic`) y Efectos/Ambiente, con persistencia en `PlayerPrefs`. |
| `Assets/Scripts/UI/BrightnessController.cs` | Ajuste de exposición final mediante un `Volume` global de URP (`ColorAdjustments.postExposure`), con persistencia en `PlayerPrefs`. |
| `Assets/Editor/SetupPauseMenus.cs` | Herramienta de Editor (**Tools > Escape > Setup Pause Menus**) que genera los Font Assets SDF y hornea la jerarquía dentro de `Level1_House.unity`. |

---

## 2. Jerarquía y flujo de estados (`PauseMenu`)

### Jerarquía generada

- `PauseMenu` (`PauseMenu`, `BrightnessController`, `AudioSettingsController`)
  - `MenuCanvas` (`Canvas` ScreenSpaceOverlay, `sortingOrder = 300`, `CanvasScaler` 1920 × 1080)
    - `Backdrop` (fondo negro semitransparente + viñeta en los 4 bordes)
    - `PausePanel` (`CanvasGroup`)
    - `HelpPanel` (`CanvasGroup`)
    - `OptionsPanel` (`CanvasGroup`)

### Funcionamiento de la pausa

1. **Entrada y salida (`Update` / `HandleEscape`)**:
   - No interfiere si `CaptureSequence.InProgress` o `Level1Progress.Escaped` están activos.
   - Desde `Playing`, `Esc` abre `PausePanel`.
   - Desde `Pause`, `Esc` reanuda el juego.
   - Desde `Help` u `Options`, `Esc` regresa siempre a `PausePanel` (nunca directo al juego).
2. **Congelación segura (`FreezeGame` / `RestoreGame`)**:
   - Guarda `Time.timeScale` y `AudioListener.pause` antes de pausar.
   - Desactiva únicamente los `Behaviour` que estaban habilitados (jugador, linterna, monstruo y `NavMeshAgent`) y los guarda en `disabledByPause` para restaurar su estado exacto al reanudar.
   - Establece `Time.timeScale = 0f` y `AudioListener.pause = true` mientras dura la pausa.
3. **Transiciones (`ShowOnly` / `Fade`)**:
   - Usa corrutinas con `Time.unscaledDeltaTime` (`FadeTime = 0.18f`) para interpolar `CanvasGroup.alpha` suavemente aunque `Time.timeScale` sea `0`.

---

## 3. Diseño visual y estructura de los paneles

### Paleta e identidad visual

- **Superficies**: negro carbón (`PanelBg`) y gris carbón interior (`PanelInner`).
- **Fondo (`Backdrop`)**: oscurece la escena al 88 % con viñeta en los 4 bordes para dejar entrever la casa detrás del menú.
- **Acentos**: borgoña muy apagado en bordes finos (1 px), doble marco interior (`HairlineDark`), esquinas en L (`CornerTL_*`, `CornerTR_*`, `CornerBL_*`, `CornerBR_*`), separadores y diamantes vectoriales rotados 45° (`AddDiamond`).
- **Textos**: blanco hueso (`Bone`) en títulos y elementos principales; gris cálido (`BodyGrey`, `MutedGrey`, `DimGrey`) en cuerpo, subtítulos y pies.

### `PausePanel` (`450 × 550`)
- **Encabezado**: etiqueta `ESCAPE DE LA OSCURIDAD`, título `PAUSA`, subtítulo en cursiva `La noche espera…`, diamante decorativo y botón de cierre `×` en la esquina superior derecha.
- **Botones**:
  - `ContinueButton` (*Continuar*): destacado con mayor altura (`48 px`), fondo borgoña oscuro, barra lateral izquierda y brillo superior sutil.
  - `HelpButton` (*Ayuda*), `OptionsButton` (*Opciones*), `RestartButton` (*Reiniciar partida*) y `ExitButton` (*Salir al menú principal*): tamaño uniforme (`312 × 42 px`) y separación constante (`48 px` de pitch).
- **Pie**: indicación `ESC · VOLVER AL JUEGO` y `ExitStatus` para avisar cuando aún no existe escena de menú principal.

### `HelpPanel` (`860 × 650`)
Organizado en **dos columnas** divididas por una línea vertical sutil:
- **Columna izquierda (`CONTROLES`)**: lista de teclas resaltadas en blanco hueso y su acción.
- **Columna derecha (`OBJETIVO DEL NIVEL` y `CONSEJOS DE SUPERVIVENCIA`)**: explicación del objetivo del nivel 1 y consejos prácticos para evitar al monstruo.
- **Pie**: botón `HelpBackButton` (*Volver a pausa*).

### `OptionsPanel` (`520 × 580`)
Contiene cuatro controles construidos con el helper unificado `AddOptionSlider(...)`:
1. `VOLUMEN GENERAL`
2. `MÚSICA AMBIENTAL`
3. `EFECTOS Y AMBIENTE`
4. `BRILLO`

Cada fila muestra el nombre de la opción, un `Slider` de Unity UI (`0` a `100`, números enteros) y el porcentaje actual (`%`) a la derecha. Al final incluye `ResetBrightnessButton` (*Restaurar valores*) y `OptionsBackButton` (*Volver a pausa*).

---

## 4. Tipografía SDF (TextMeshPro)

Para evitar textos pixelados y bordes dentados en cualquier resolución:

- **Fuentes importadas** en `Assets/UI/Fonts/`:
  - `Montserrat-SemiBold.ttf` → `Montserrat-SemiBold SDF.asset` (títulos principales: `PAUSA`, `AYUDA`, `OPCIONES`).
  - `Montserrat-Bold.ttf` → `Montserrat-Bold SDF.asset` (encabezados: `ESCAPE DE LA OSCURIDAD`, `CONTROLES`, `OBJETIVO DEL NIVEL`, `CONSEJOS DE SUPERVIVENCIA`, `BRILLO` y etiquetas de sliders).
  - `Inter-Regular.ttf` → `Inter-Regular SDF.asset` (subtítulos en cursiva, botones, descripciones, controles, porcentajes y avisos).
- **Configuración SDF**:
  - Generados con `samplingPointSize = 90`, `atlasPadding = 9`, `GlyphRenderMode.SDFAA` y atlas de `1024 × 1024`.
  - Caracteres ASCII y del español pre-poblados con `TryAddCharacters(...)`.
  - Uso de `FontStyles.Normal` sobre las variantes nativas (sin dilatación artificial `Bold`), `extraPadding = true`, escala `(1, 1, 1)` y `CanvasScaler` en `ScaleWithScreenSize` (`1920 × 1080`, `matchWidthOrHeight = 0.5`).

---

## 5. Sistema de Audio (`AudioSettingsController`)

El proyecto utiliza distintas fuentes de sonido; `AudioSettingsController` las coordina sin duplicar ningún `AudioSource`:

| Control | Qué modifica | Clave `PlayerPrefs` | Valor por defecto |
|---|---|---|---|
| **Volumen general** | `AudioListener.volume` (`0f` a `1f`) | `EscapeDeLaOscuridad.MasterVolume` | `100` |
| **Música ambiental** | `AudioSource` del objeto `BackgroundMusic` (multiplica su volumen base `0.2f`) | `EscapeDeLaOscuridad.MusicVolume` | `100` |
| **Efectos y ambiente** | `masterVolume` de `AmbientAudio`, `MonsterAudio`, `FearAudio` y `PlayerFootsteps`, además de `AudioSettingsController.SfxScale` en `CaptureSequence` y `ScareDirector` | `EscapeDeLaOscuridad.SfxVolume` | `100` |

`AudioSettingsController` captura el volumen base de cada componente la primera vez que lo lee y ejecuta una re-aplicación un frame después de `Start()` (`ApplyAfterSceneStart`) para asegurar que `PlayerFootsteps` y `MonsterAudio` (que `AmbientAudio.Start()` puede añadir dinámicamente) reciban el volumen guardado.

---

## 6. Sistema de Brillo (`BrightnessController`)

`BrightnessController` controla la luminosidad de la imagen final sin alterar las luces de la escena:
- Crea un `Volume` global de URP (`priority = 1000`) con `ColorAdjustments` y activa `renderPostProcessing = true` en `Camera.main` en tiempo de ejecución.
- Mapea el rango `0 % – 100 %` a `postExposure` entre `-1.0` y `+1.5` (`50 % = 0.0`, sin alterar la iluminación original).
- Guarda la preferencia en `PlayerPrefs` bajo `EscapeDeLaOscuridad.Brightness` (valor por defecto: `50`).

---

## 7. Reconstrucción automática en el Editor

`SetupPauseMenus` permite:
- Reconstruir y guardar automáticamente la UI en `Level1_House` tras compilar (`BakeOnFirstCompile`) o manualmente desde **Tools > Escape > Setup Pause Menus**.
- Verificar que todas las referencias de `PauseMenu` y el `EventSystem` estén asignadas mediante **Tools > Escape > Validate Pause Menus**.
- Si la escena se cargara sin haber ejecutado el menú de Editor, `PauseMenu.Awake()` llama a `PauseMenuBuilder.EnsureUI(this)` como respaldo automático en tiempo de ejecución.
