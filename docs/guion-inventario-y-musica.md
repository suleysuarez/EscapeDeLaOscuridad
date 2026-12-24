# Guion corto — Inventario y música

Documento para **explicar en 2–3 minutos** cómo están hechos el inventario y el
audio de *Escape de la oscuridad*. No es documentación técnica completa: es una
chuleta para la defensa, con los scripts, las líneas clave y las palabras que
conviene decir.

---

## La idea en una frase

> «El inventario es una **lista de nombres** con una barra de iconos, y el audio
> no usa `AudioMixer`: un solo script reparte **tres volúmenes** guardados en
> `PlayerPrefs`, y casi todos los sonidos se **generan por código**.»

---

## 1. Inventario

### Cómo lo explico (4 pasos)

1. **Qué guarda.** Una lista de textos (`List<string>`) con los nombres de los
   objetos que llevas: `"Linterna"`, `"Llave"`. No hay cantidades ni arrastrar.
2. **Cómo se usa.** Cualquier objeto del mundo llama a `Add("Llave")` al
   recogerse; la linterna pregunta `Has("Linterna")`; la puerta llama a
   `Remove("Llave")` al gastarla.
3. **Cómo se ve.** `OnGUI` dibuja una barra centrada abajo con los iconos de la
   lista `Icons`. La ranura elegida se marca con un borde amarillo.
4. **Extras.** `1`–`9` o la rueda cambian de objeto; `G` bota el seleccionado
   (raycast al suelo para que no caiga dentro de una pared) y se puede recoger
   otra vez con `E`. Dentro de un escondite solo funciona `E`.

### Script

**`Assets/Scripts/Interaction/PlayerItems.cs`** → componente `PlayerItems` en el
objeto `Player`.

Se apoya en:

| Script | Para qué |
|---|---|
| `Interaction/Interactable.cs` | Marca el objeto como usable con `E` |
| `Interaction/PlayerInteractor.cs` | Busca el más cercano y muestra «[E] …» |
| `Interaction/FlashlightController.cs` | Enciende la linterna si `Has("Linterna")` |
| `Interaction/KeySpawner.cs` / `KeyContainer.cs` | Esconden y entregan la llave |
| `Interaction/Level1ExitDoor.cs` | `Remove("Llave")` al abrir la puerta |

### Líneas clave (para señalar en pantalla)

```csharp
private readonly List<string> items = new List<string>();

public bool Has(string itemName) { return items.Contains(itemName); }

public void Add(string itemName)
{
    if (!items.Contains(itemName)) { items.Add(itemName); /* … */ }
}
```

```csharp
// Botar: se quita de la barra, se busca un punto libre y se muestra el objeto
Remove(itemName);
NoiseSystem.Make(transform.position, 0.5f, 8f); // el golpe lo oye el monstruo
entry.pickupObject.SetActive(true);
```

```csharp
[Serializable]
public class ItemIcon { public string itemName; public Texture2D icon;
                        public GameObject pickupObject; }
```

### Palabras clave

`lista de strings` · `por nombre` · `Add / Has / Remove` · `barra de iconos` ·
`OnGUI` · `raycast al suelo` · `G = botar` · `sin cantidades` · `sin arrastrar` ·
`el nombre debe coincidir`.

### Frase para la defensa

> «Elegí una lista de nombres y no ScriptableObjects porque en el nivel solo hay
> dos objetos: así el sistema cabe en un script y se entiende de un vistazo. El
> precio es que el nombre es la única clave, y tiene que estar escrito igual en
> todos los scripts.»

---

## 2. Música y sonido

### Cómo lo explico (5 pasos)

1. **La música** es un `AudioSource` en el objeto `BackgroundMusic`
   (`Horror_Ambient.mp3`), en bucle y con volumen base **0.2**.
2. **El control** está en `AudioSettingsController`: guarda tres porcentajes
   (maestro, música, efectos) en `PlayerPrefs` y los aplica al instante y al
   cargar la escena.
3. **El reparto.** Maestro → `AudioListener.volume`; música → volumen base × %;
   efectos → `masterVolume` de `AmbientAudio`, `MonsterAudio`, `FearAudio` y
   `PlayerFootsteps`, más `SfxScale` en los sonidos de un solo uso.
4. **Los sonidos.** Casi ninguno es un archivo: `ProceduralSounds` genera los
   clips (pasos, respiración, gruñido, latido, lluvia, crujidos…) y
   `InteractionSounds` es la fachada para puertas, muebles, recogida y linterna.
5. **La pausa** usa `AudioListener.pause`; al cerrar el juego los volúmenes
   siguen guardados.

### Scripts

| Script | Papel |
|---|---|
| **`Assets/Scripts/UI/AudioSettingsController.cs`** | Los tres volúmenes y `PlayerPrefs` |
| `Assets/Scripts/Level/ProceduralSounds.cs` | Genera los clips en código y los reproduce en 3D |
| `Assets/Scripts/Interaction/InteractionSounds.cs` | Puerta, mueble, recogida, caída, linterna |
| `Assets/Scripts/UI/MenuSounds.cs` | Hover y clic del menú |
| Objeto `BackgroundMusic` | `AudioSource` de la música |

### Líneas clave

```csharp
public const string MusicPrefKey = "EscapeDeLaOscuridad.MusicVolume";

AudioListener.volume = masterPercent / 100f;                 // maestro
musicSource.volume  = baseMusicVolume * (musicPercent / 100f); // música
ambientAudio.masterVolume = baseAmbientVolume * scale;         // efectos
```

```csharp
PlayerPrefs.SetInt(MusicPrefKey, musicPercent);
PlayerPrefs.Save();
```

```csharp
ProceduralSounds.PlayAt(clip, position, volume, maxDistance); // sonido 3D temporal
```

### Palabras clave

`sin AudioMixer` · `AudioSource` · `AudioListener.volume` · `PlayerPrefs` ·
`volumen base × porcentaje` · `se aplica al mover el slider` · `procedural` ·
`generado en código` · `sonido 3D` · `SfxScale` · `AudioListener.pause`.

### Frase para la defensa

> «En vez de montar un `AudioMixer` —que era más configuración de la que
> necesitaba—, un script guarda tres porcentajes y multiplica el volumen base de
> cada fuente. Así el mismo ajuste vale para el menú y para el nivel, y no hay
> que duplicar la lógica.»

---

## 3. Cómo se conectan inventario y audio

| Acción | Inventario | Sonido |
|---|---|---|
| Recoger | `PlayerItems.Add("Linterna")` | `InteractionSounds.Pickup` |
| Botar | `PlayerItems.Remove(...)` | `InteractionSounds.Drop` + ruido para el monstruo |
| Linterna | `Has("Linterna")` | `InteractionSounds.Flashlight` |
| Abrir puerta | — | `InteractionSounds.Door` |
| Usar la llave | `Remove("Llave")` | `InteractionSounds.Door` |

Cierre útil: **los sistemas hablan por métodos públicos** (`Add`, `Has`,
`Remove`) y no se conocen entre sí; el audio se llama desde el sitio donde
ocurre la acción.

---

## 4. Posibles preguntas (respuestas cortas)

- **¿Por qué no ScriptableObjects?** El alcance es de dos objetos; una lista de
  nombres es suficiente y se depura mejor.
- **¿Por qué `OnGUI` para la barra?** Son dos iconos y no necesitaba prefabs ni
  un Canvas aparte; además se oculta sola con `PauseMenu.IsOpen`.
- **¿Y si un nombre no coincide?** El objeto entra en la barra pero no funciona:
  `PlayerItems` avisa si falta el `pickupObject` y la linterna no responde.
- **¿La música se apaga en el jumpscare?** No, se decidió dejarla; el ambiente
  sí se detiene.
- **¿Dónde se guardan los ajustes?** En `PlayerPrefs`, con claves
  `EscapeDeLaOscuridad.*Volume`.
- **¿Está mezclado para altavoces?** Está pensado para auriculares; falta la
  revisión final en los altavoces del equipo.

---

## 5. Chuleta de 30 segundos

> «El inventario es `PlayerItems`, una lista de nombres que dibuja su barra
> abajo y permite botar con `G`. La música es un `AudioSource` en
> `BackgroundMusic`; `AudioSettingsController` guarda maestro, música y efectos
> en `PlayerPrefs` y multiplica el volumen base de cada fuente. No hay
> `AudioMixer`, y los efectos se generan por código con `ProceduralSounds`.»
