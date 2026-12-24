# Linterna real y atmósfera nocturna

La linterna del Nivel 1 **ya era un Spot Light dinámico** (`Light` de Unity,
tipo Spot, con sombras). No se ha sustituido: se ha mejorado, porque el motor
ya proyecta luz real sobre la casa, los muebles y el monstruo. Lo que faltaba
era el aire iluminado (haz visible), el polvo en suspensión y un movimiento
natural de la mano.

Todo es dinámico: no hay imágenes animadas ni efectos pregrabados.

## Qué se añade

### `FlashlightBeam` (`Assets/Scripts/Interaction/FlashlightBeam.cs`)

Se coloca en el mismo objeto `Player/Flashlight`, junto al `Light` y a
`FlashlightController`. No crea una segunda luz: lee la luz existente.

- **Color cálido** del Spot Light y respiración muy lenta de la intensidad
  (sin parpadeos).
- **Oscilación de la mano** con `PerlinNoise` (giro suave alrededor de la
  rotación original). Al estar en el mismo transform que el foco, el haz real
  se mueve con la linterna.
- **Haz cónico visible**: una malla de cono translúcida y aditiva, generada
  por código, con degradado de opacidad desde la lente hasta el final. Usa el
  shader propio `Assets/Shaders/Resources/FlashlightBeam.shader`.
- **Polvo en el haz**: sistema de partículas con forma de cono, partículas
  pequeñas que flotan y se desvanecen. Vive fuera del jugador para que también
  se vea en primera persona (que oculta los renderers del jugador) y se
  coloca sobre la luz cada frame.
- Todo se apaga solo cuando `FlashlightController` apaga la luz (al soltar la
  linterna o con `F`).

### `NightAtmosphere` (`Assets/Scripts/Level/NightAtmosphere.cs`)

Activa la niebla de la escena (`RenderSettings.fog`) con modo exponencial al
cuadrado, color azulado y densidad muy baja, que respira un ±14 % lentamente.
No añade draw calls. El menú principal tiene su propia niebla de UI y no se
ve afectado.

## Cómo instalarlo

1. Abrir `Assets/Scenes/Level1_House.unity`.
2. **Tools > Escape > Setup Flashlight And Night Atmosphere**.
   - Ajusta el Spot Light existente (color cálido, 90°, 18 m, sombras duras).
   - Añade `FlashlightBeam` a `Player/Flashlight` si no estaba.
   - Crea el objeto `NightAtmosphere` si no estaba.
   - Es seguro repetirlo: no duplica componentes ni objetos.
3. Guardar (`Ctrl+S`).
4. Play Mode:
   - Recoger la linterna (objeto `Linterna`) y pulsar `F`.
   - En isométrico (`V`) se ve el cono y el polvo.
   - En primera persona se ve la luz real sobre el escenario y el polvo, sin el
     cono (evita que la cámara quede dentro del cono).

El menú **Setup** no toca movimiento, cámara, IA del monstruo, inventario ni
interacción.

## Ajustes en el Inspector

`Player/Flashlight` → `FlashlightBeam`:

| Campo | Para qué | Valor inicial |
|---|---|---|
| `Warm Color` | Tono de la linterna | cálido `(1, 0.89, 0.74)` |
| `Intensity Breathing` | Cuánto varía la intensidad | `0.055` |
| `Breathing Speed` | Velocidad de esa variación | `0.55` |
| `Sway` / `Sway Angle` | Movimiento de la mano y grados máximos | `0.85°` |
| `Sway Speed` | Velocidad del balanceo | `0.38` |
| `Beam Alpha` | Opacidad del cono | `0.10` |
| `Beam Length` | Longitud visible del haz (m) | `5.5` |
| `Beam Width` | Ancho del cono respecto al foco | `0.95` |
| `Beam Fade Power` | Caída de opacidad al fondo | `1.7` |
| `Dust Rate` | Partículas por segundo | `16` |
| `Dust Alpha` | Opacidad del polvo | `0.55` |
| `Hide Beam In First Person` | Ocultar el cono en primera persona | activo |

`NightAtmosphere` (objeto `NightAtmosphere`):

| Campo | Para qué | Valor inicial |
|---|---|---|
| `Enable Fog` | Activar/desactivar la niebla | activo |
| `Fog Color` | Color de la niebla | azul noche |
| `Fog Density` | Densidad base | `0.016` |
| `Density Variation` | Cuánto respira | `0.14` |
| `Variation Speed` | Velocidad del cambio | `0.06` |

`Player/Flashlight` → `Light`: la intensidad, el ángulo (`Spot Angle`) y el
alcance (`Range`) siguen siendo los del Spot Light normal de Unity y se pueden
ajustar como siempre. El script no los sobrescribe.

## Rendimiento (Intel UHD)

- Una sola luz dinámica adicional no existe: se reutiliza la linterna.
- El cono son ~66 triángulos y un shader sin luces.
- El polvo son como máximo 220 partículas pequeñas.
- La niebla es una operación por píxel que URP ya tiene.
- Las sombras del foco son duras (`Hard`) para abaratar.

## Qué comprobar

- `F` enciende y apaga; al soltar la linterna se apaga.
- El haz ilumina paredes y suelo al girar; la luz no atraviesa las paredes
  (el cono visual sí puede sobresalir un poco, es solo aire).
- El polvo solo aparece con la luz encendida.
- El monstruo sigue detectando la linterna encendida (usa la misma `Light`).
- No hay errores en Console ni parpadeos.
