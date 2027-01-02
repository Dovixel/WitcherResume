# Witcher Resume App 1.1.0 · Dovixel

Parte de **Witcher Resume**. Suspende juegos en segundo plano y reanúdalos **exactamente donde estaban, sin pantallas de carga**, al estilo de la reanudación rápida de las consolas. Funciona con The Witcher 3 y con casi cualquier juego de PC.

## Cómo funciona

Al suspender, el programa **congela el proceso del juego**. El juego se queda en la memoria tal cual, sin usar CPU ni GPU, su sonido se silencia y **su icono desaparece de la barra de tareas**: los juegos congelados solo se ven en el panel de Witcher Resume.

Al reanudar aparece un aviso **«Reanudando»** con una barra de progreso. El juego espera 1,5 segundos **y a que sueltes todas las teclas y el ratón**, para que el atajo, el Enter o un clic no lleguen al juego como una acción. Después vuelve su icono, recupera el sonido y sigue en el mismo instante. La espera se cambia con `ResumeDelayMs` en el `.ini` (de 0 a 5000 ms). Puedes tener **varios juegos suspendidos** a la vez y saltar entre ellos.

### Programas con varias ventanas

Si el programa tiene varias ventanas, **se suspenden todas a la vez**, aunque cada una sea un proceso distinto. Desaparecen de la pantalla y de la barra de tareas (también los diálogos y las paletas flotantes) y en el panel se ven como **un solo elemento** con el número de ventanas. Al reanudar vuelven todas como estaban: maximizadas, minimizadas o normales, y delante la que tenías delante.

* Si el programa está ocupado («No responde»), también se suspende y se guarda. Al reanudar sigue con lo que hacía, y sus ventanas vuelven cuando termina.
* Suspender un lanzador (Steam, GOG Galaxy…) no congela los juegos que abriste desde él.
* Java, Python y similares ejecutan programas que no tienen nada que ver entre sí: ahí solo se suspende el programa que tienes delante.

No hace falta instalar nada: es un único `.exe` de unos 750 KB y usa el .NET Framework que ya trae Windows 10/11.

El icono es un diseño original: un cuervo de tinta con salpicaduras sobre pergamino. Lo genera `art/raven.py` y no usa ningún arte oficial del juego.

## Uso

1. Abre `WitcherResume.exe`. Se abre el **panel** y el cuervo de tinta se queda junto al reloj.
2. Usa los atajos:

| Atajo | Qué hace |
|---|---|
| **Ctrl+Alt+F7** | Suspende el juego que tienes delante. Si pulsas el atajo desde el escritorio, reanuda el último juego suspendido. |
| **Ctrl+Alt+F8** | Cambia de juego: suspende el actual y reanuda el anterior. |
| **Ctrl+Alt+F9** o **clic en el icono** | Abre el panel. |
| **Clic derecho en el icono** | Menú rápido: abrir el panel, reanudar un juego, *Reanudar todos* y *Salir*. |

### El panel

Es la ventana de Witcher Resume: a la izquierda, tus juegos suspendidos con su icono y desde cuándo; a la derecha, el cuervo, tu nombre de usuario de Windows y la hora.

* **Clic o Enter** en un juego, o el botón **▶ WITCHER RESUME**: lo reanuda (el botón reanuda el juego seleccionado o, si no, el último suspendido).
* Si abres el panel con Ctrl+Alt+F9 **mientras juegas**, ese juego aparece arriba como *Jugando ahora*. Enter lo suspende.
* Abajo: *Reanudar todos*, *Editar atajos* (abre el `.ini` en el Bloc de notas) y *Salir*.
* Flechas o rueda del ratón para moverte. **Esc**, la **X** o hacer clic fuera lo cierran (la app sigue en la bandeja).

Para que arranque con Windows sin abrir el panel, crea un acceso directo con `WitcherResume.exe --tray` en la carpeta de Inicio (`Win+R` → `shell:startup`).

Ejemplo: juegas a The Witcher 3 y pulsas Ctrl+Alt+F7. Abres otro juego y juegas un rato. Pulsas Ctrl+Alt+F8: el otro juego se congela y vuelves a Novigrado en el mismo segundo en que lo dejaste.

Los atajos se cambian en `WitcherResume.ini`, que se crea junto al `.exe` la primera vez que lo abres. Después de cambiarlos, cierra y vuelve a abrir Witcher Resume.

## Seguridad

* **Salir reanuda todo.** Al cerrar el programa, cerrar sesión o apagar Windows, todos los juegos se descongelan antes.
* Si el programa se cierra de golpe, recuerda qué juegos seguían congelados. La próxima vez que lo abras te avisa y podrás reanudarlos.
* **Se niega a congelar** programas de Windows (como el Explorador o el escritorio) y a sí mismo.
* Los juegos que se ejecutan como administrador no se pueden suspender, salvo que abras también este programa como administrador.

## Límites y avisos

* **No uses Witcher Resume App con juegos online ni con antitrampas** (por ejemplo, shooters competitivos). Te desconectará de la partida y el antitrampas podría verlo como manipulación. The Witcher 3 no tiene antitrampas.
* **Memoria:** cada juego suspendido sigue ocupando RAM y memoria de la tarjeta gráfica. Con 2 o 3 juegos grandes puedes notar el PC más justo.
* **No sobrevive a apagar el PC.** Para eso usa la **hibernación** de Windows: guarda toda la memoria en el disco y al encender vuelves con el juego congelado tal cual. Como red de seguridad en The Witcher 3, usa también el mod de Witcher Resume (incluido en este mismo proyecto), que guarda y reanuda la partida al arrancar.
* El `.exe` no está firmado. Windows SmartScreen puede avisar la primera vez («Más información → Ejecutar de todas formas»).
* Si algún juego se queda con la pantalla en negro al volver, sube `MinimizeDelayMs` en el `.ini` (por ejemplo a 2500). Ese valor es el tiempo que se le da al juego para soltar la pantalla antes de congelarlo.

## Compilar

Requiere Python con Pillow y NumPy (`python -m pip install pillow numpy`) para generar el arte.

```
python src/build.py
```

Compila con el `csc.exe` incluido en Windows, dibuja una vista previa del panel (`qa/panel-preview.png`), ejecuta la autoprueba (`qa/selftest.txt`) y genera `Witcher-Resume-App-1.1.0.zip`.

`WitcherResume.exe --qa-cycle <carpeta>` hace una prueba completa con la app real: congela un programa de prueba con dos procesos y seis ventanas, comprueba que todas se guardan, que la reanudación espera y que vuelven como estaban, y guarda capturas en esa carpeta.
