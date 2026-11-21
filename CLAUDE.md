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
-   Linterna del nivel 1: batería ilimitada.
-   Llave: abre la salida del nivel 1.
-   Tres fusibles: activan el generador del nivel 2.
-   Tres componentes: permiten reparar la radio del nivel 3.
-   Escondites: armarios, debajo de mesas o detrás de muebles.
-   Captura: jumpscare y pantalla «¡TE ATRAPÓ!». El botón «Reintentar»
    reinicia solo el nivel actual.
-   Pausa por implementar.

No implementar combate, armas ni inventario complejo.

## 5. Estado actual del prototipo

Este estado proviene de lo que el usuario ha reportado; no se ha
inspeccionado directamente el proyecto. Verifica los archivos y la
escena reales antes de hacer cambios.

-   Se creó una escena para el primer nivel, aparentemente llamada
    `Level1_House` (confirmar en Unity).
-   Existe un suelo `Floor` y cuatro paredes construidas con cubos:
    `Wall_Back`, `Wall_Front`, `Wall_Left`, `Wall_Right`.
-   El jugador provisional es una cápsula llamada `Player`.
-   Se agregó `Character Controller`.
-   El script `PlayerMovement` permite moverse con WASD. El usuario
    confirmó que funciona.
-   Se creó `CameraFollow`, asignado a `Main Camera`; la cámara sigue al
    jugador. El usuario confirmó que funciona.
-   Se creó `Flashlight` como hijo de `Player`, con una luz `Spot`.
-   Configuración aproximada de la luz: Range 12, Intensity 4, Outer
    Spot Angle 55, sin sombras.
-   Se creó `FlashlightController` para alternar la luz con `F`.
-   Hubo errores `CS0101` y `CS0111` por declaraciones duplicadas de
    `FlashlightController`. El usuario localizó dos coincidencias y
    eliminó un archivo duplicado. Después informó que la búsqueda
    mostraba una sola coincidencia.
-   El usuario sigue reportando que `F` no funciona. La luz solo se
    enciende/apaga manualmente desde el checkbox del componente `Light`,
    y el checkbox se desmarca al iniciar Play.
-   Se intentó renombrar un archivo que el usuario escribió como
    `Flashligth`; la ortografía correcta es `Flashlight`. Verifica que
    el archivo y la clase coincidan exactamente como
    `FlashlightController`.
-   No considerar resuelta la linterna hasta probarla en Play Mode y
    observar iluminación real en la ventana Game.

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

Orden recomendado, verificando primero el estado real:

1.  Revisar Console y dejar el proyecto sin errores de compilación.
2.  Revisar `FlashlightController.cs`, confirmar que solo exista una
    clase y que la referencia `Light` apunte al objeto `Flashlight`
    correcto.
3.  Resolver y probar el encendido/apagado con `F`. Confirmar que Game
    tenga el foco y que el sistema de entrada de Unity coincida con el
    código.
4.  Confirmar iluminación real en Game, no solo el gizmo del cono en
    Scene.
5.  Hacer que el protagonista gire hacia la dirección de movimiento si
    la linterna debe apuntar hacia delante.
6.  Mejorar el bloqueout de la casa con puertas, ventanas y elementos
    básicos.
7.  Crear interacción sencilla y recoger la llave.
8.  Incorporar la criatura y su IA básica.
9.  Implementar captura, reintento y transición de nivel.
10. Reutilizar sistemas en los niveles 2 y 3.

No avanzar a nuevas mecánicas mientras existan errores de compilación o
el sistema actual no esté probado.

## 11. Criterio de éxito

El objetivo no es un juego comercial complejo. Se busca un prototipo
universitario coherente, jugable y estable, con tres niveles cortos,
controles comprensibles, estética Low Poly y sistemas sencillos
implementados en Unity con C#.
