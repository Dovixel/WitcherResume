# Witcher Resume

**1.0.0-alpha · The Witcher 3 Remastered 5.x (GOG DX12 5.0.0.1090142) · Dovixel**

Proyecto en dos piezas con el mismo nombre:

| Pieza | Archivo | Qué hace |
|---|---|---|
| **Mod** | `Witcher-Resume-1.0.0-alpha-Remastered.zip` | Crea puntos de reanudación y, al arrancar el juego, te deja donde lo dejaste. Este documento explica el mod. |
| **App de PC** | `Witcher-Resume-App-1.1.0.zip` | Congela el juego en memoria y lo reanuda en el mismo segundo, sin cargas. Admite varios juegos, programas con varias ventanas y cambiar entre ellos. Instrucciones en [app/LEEME.md](app/LEEME.md). |

Imágenes de presentación (inglés y español, 1920×1080) en `images/en` y `images/es`. Todo el arte es original y está generado por código: un cuervo de tinta con salpicaduras sobre pergamino (`art/raven.py`). No usa capturas, arte oficial del juego ni logos de consolas.

Reanudación rápida al estilo de las consolas actuales: cierras el juego cuando quieras y, al volver a abrirlo, apareces donde lo dejaste sin pasar por el menú.
El juego no permite congelar la memoria del proceso como hace la consola. Por eso el mod crea **puntos de reanudación** (partidas guardadas normales) en el momento justo y **las carga solo** al arrancar.

## Qué hace

| Función | Cuándo | Por defecto |
|---|---|---|
| **Reanudar al instante** | El primer menú principal de cada arranque carga la partida más reciente, como el botón *Continuar*, con sus comprobaciones de mods. Ocurre una sola vez por arranque: si sales al menú principal, el menú se queda. | Activado |
| **Punto al pausar** | Al abrir el menú de pausa (Esc), si llevas al menos 1 minuto de juego desde el último guardado. | Activado |
| **Punto al salir** | Antes de *Salir al menú principal* o *Salir del juego*: guarda, espera a que termine y sale. Si vuelves a confirmar la salida mientras guarda, sale en el acto. | Activado |
| **Punto periódico** | Cada 5/10/15/30 min de juego real (no cuenta el tiempo en pausa), solo fuera de combate, diálogos y escenas. | Cada 10 min |
| **Tecla Suspender (F7)** | Guarda y sale al escritorio (o al menú principal) con una sola pulsación. Funciona a pie y a caballo. | Escritorio |
| **Aviso "Reanudado"** | Mensaje breve en pantalla tras la reanudación automática. | Activado |

Nunca guarda si el juego tiene el guardado bloqueado (combate, escenas, ciertas misiones). En ese caso la salida funciona como siempre y la tecla F7 avisa de que ahora no se puede suspender. Si un guardado falla, no sale: te avisa y la siguiente salida funciona como en el juego sin el mod.

### Tipo de punto de reanudación

* **Guardado rápido (recomendado):** usa la única ranura de guardado rápido y la sobrescribe. No llena la carpeta de partidas. **Sustituye tu guardado rápido (F5)**; las partidas manuales y los autoguardados no se tocan.
* **Autoguardado nuevo:** crea un autoguardado cada vez. Conserva tu guardado rápido, pero ocupa más disco: tu instalación ya tiene 47 autoguardados acumulados.

## Instalar

1. Cierra el juego y haz copia de `Documentos\The Witcher 3\gamesaves`.
2. En The Witcher 3 Mod Manager importa **Witcher-Resume-1.0.0-alpha-Remastered.zip** como un único mod (`modWitcherResume`). Acepta la integración de controles y menú si te la ofrece.
3. Arranca el juego. Si hay error de compilación, anota el mensaje y no guardes.
4. Opciones: **Opciones > Mods > Witcher Resume**. La tecla se cambia en los controles de teclado si W3MM integró el fragmento; si no, cambia `IK_F7` en `input.settings` (secciones `[Exploration]` y `[Horse]`).

¿Quieres llegar al menú principal sin reanudar (nueva partida, cargar otra)? Desactiva *Reanudar al instante* o, ya dentro de la partida, usa *Salir al menú principal*: en ese arranque ya no se volverá a reanudar sola.

## Compatibilidad

Solo usa anotaciones encadenadas (`@wrapMethod`/`@addMethod`/`@addField`) sobre `CR4Game`, `CR4IngameMenu` y `W3PlayerWitcher`; no sustituye archivos del juego. Comprobado contra los mods instalados: Wearable Lantern también envuelve `CR4Game.OnSaveCompleted` del mismo modo, así que se encadenan. F7 estaba libre en tu `input.settings`.

## Estado del alfa

Comprobaciones offline superadas (`qa/resultados.txt`): ZIP reproducible, textos ES/EN en formato v164 y sin choques con los del juego. Además, todas las funciones y eventos usados existen en los scripts instalados.

Falta probarlo en partida:
1. Que compila.
2. Que la reanudación al arrancar funciona.
3. Que al salir espera al guardado.
4. Que F7 sale bien.
5. Que el guardado rápido usa una sola ranura.

## Reconstruir

```
python src/build.py            # mod
python qa/validate.py
python app/src/build.py        # app, icono e imágenes (requiere: python -m pip install pillow numpy)
```
