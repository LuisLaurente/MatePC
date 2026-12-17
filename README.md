# MatePC para Windows

Una PC con dos monitores comparte el mouse y el teclado con una laptop. Cada equipo ejecuta sus aplicaciones. MatePC permite transmitir la mezcla de sonido de la laptop hacia la salida predeterminada de la PC. Moonlight es opcional. MatePC no transmite vídeo ni mueve ventanas entre sistemas.

**MatePC 1.0 RC1** · Compila en Windows con .NET Framework 4.8 desde la raíz del repositorio.

- Ejecuta `.\build.cmd --compile-only` para generar `MatePC-1.0-RC1.exe`.
- Ejecuta `.\package.cmd` para generar también `MatePC-Setup-1.0-RC1.exe`.

Si usabas una versión con el nombre anterior, desactiva su inicio automático y ciérrala en ambos equipos. Abre MatePC en la PC y en la laptop y vuelve a vincularlas. MatePC usa su propia carpeta de datos y conserva intactos los archivos de la versión anterior.

**Estado** · Candidata a versión estable. La instalación y las pruebas integrales están pendientes.  
**Última revisión** · 17 de diciembre de 2026

[Guía de uso](#primera-prueba-entre-equipos) · [Plan de trabajo](#plan-de-trabajo) · [Desarrollo](#desarrollo)

| Función | Evidencia disponible |
| --- | --- |
| Distribución 1.0 RC1 | Ejecutable portátil compilado. Pendiente generar el MSI de MatePC y validar instalación, mantenimiento y desinstalación. |
| Uso diario 0.8 | Inicio opcional, bandeja y una instancia por sesión de usuario implementados. Pruebas pendientes. |
| Interfaz 0.7 | Cuatro secciones, mapa, RTT, mezclador y atajos configurables. Pendiente de revisión visual y pruebas funcionales. |
| Reconexión | Reintentos opcionales al abrir la aplicación y tras cortes de red. Pendiente de validación. |
| Vinculación | TLS, confirmación bilateral y credenciales protegidas con Windows implementados. Pendiente de validación. |
| Detección local | Anuncios de disponibilidad y selección de IPv4 implementados. Pendiente de pruebas. |
| Conexión y movimiento del mouse | Confirmados por el usuario en sus dos equipos |
| Clics, rueda y teclado | Implementados. Falta la prueba física completa |
| Audio | Implementado. Se probó el transporte con muestras sintéticas y la reproducción local con silencio. Falta la escucha entre equipos. |
| Portapapeles | Texto bidireccional implementado. Compilado sin ejecutar las pruebas de la versión 0.5. |
| Archivos | Envío por panel o por el borde compartido, con aceptación en el receptor. Pendiente de pruebas. |

## Instalación y mantenimiento

**Requisitos previstos** · Windows 10 u 11, .NET Framework 4.8, una cuenta de usuario por equipo y una red privada de confianza. Los ejecutables de esta candidata se distribuyen sin firma digital. Si usas el ZIP, extráelo antes de abrir el instalador. El archivo SHA256.txt contiene las huellas de los ejecutables para comparar las copias.

1. Cierra MatePC en la PC y la laptop desde el menú del icono junto al reloj. Si usabas el inicio con Windows en una versión portátil, desmárcalo antes de cambiar de ejecutable.
2. Copia **MatePC-Setup-1.0-RC1.exe** a cada equipo. Es el mismo instalador para los dos roles.
3. Ejecuta el instalador desde la cuenta de Windows que usará MatePC. Pulsa **Instalar**. Se usa Windows Installer con un MSI integrado, sin descargas ni cambios en el firewall.
4. Abre **MatePC** desde el menú Inicio. La aplicación y el README se instalan en **%LOCALAPPDATA%\Programs\MatePC**. El inicio automático sigue siendo opcional.
5. Elige **PC principal** en la computadora de los dos monitores y **Laptop** en la portátil. Continúa con la guía de primera conexión.

La **versión portátil** se ejecuta directamente desde **MatePC-1.0-RC1.exe**. Elige una modalidad por equipo. El instalador no sustituye los ejecutables portátiles anteriores. Ambas modalidades usan el mismo almacén de vínculos y reconexión del usuario.

### Actualizar, reparar y desinstalar

- **Actualizar** · Cierra la aplicación y abre el instalador de la versión posterior en cada equipo. Si detecta una instalación anterior de esta familia MSI, ofrecerá actualizar. La ruta instalada y los datos de usuario se conservan. Si aparece una versión más reciente, el instalador anterior bloquea la operación.
- **Reparar** · Vuelve a abrir el instalador de la misma versión para reinstalar los archivos y accesos del paquete. Conserva el instalador para esta operación.
- **Desinstalar** · Cierra la aplicación y vuelve a ejecutar el instalador. Puedes marcar **Al desinstalar, borrar los vínculos y el perfil de reconexión locales** antes de confirmar. La limpieza solo se intenta tras una desinstalación satisfactoria, afecta a ambos roles del usuario actual y también a las copias portátiles de ese usuario. El otro equipo conserva sus propios datos.
- Si desinstalas desde **Configuración de Windows → Aplicaciones**, se conserva la configuración de vinculación. Los archivos recibidos en Documentos o en el escritorio permanecen en ambos casos.

## Interfaz

Actualiza los dos equipos a la misma versión antes de conectarlos. El encabezado reúne las opciones de conexión, el estado y la latencia. El valor **RTT** estima en milisegundos el tiempo de ida y vuelta de los mensajes de control, incluido su procesamiento. El retardo de reproducción del audio se mide por separado.

| Sección | Uso |
| --- | --- |
| Pantallas | La PC elige el monitor de salida, el lado de la laptop y el tramo de cruce. El otro equipo recibe la disposición al conectar. |
| Audio y texto | Selecciona una aplicación local para cambiar su volumen o silenciarla. Pulsa **Actualizar** si acabas de abrirla. La PC tiene otro control para la señal de la laptop. Los ajustes locales afectan a la sesión de sonido de Windows. |
| Archivos | Envía, acepta o cancela transferencias. Para habilitar el panel, marca la casilla **Archivos** antes de iniciar. |
| Preferencias | Gestiona el vínculo, la reconexión, el inicio con Windows y las teclas rápidas. |

### Colocar la laptop

Antes de iniciar, arrastra la laptop en el dibujo de la PC hacia la izquierda, derecha, parte superior o inferior del monitor deseado. También puedes usar las listas. Elige **Desde** y **Hasta** en pasos del 10 %. En un borde lateral, 0 % corresponde a la parte superior. En un borde horizontal, 0 % corresponde a la izquierda. Al cruzar, ese tramo se proyecta sobre el borde completo de la laptop.

El tramo verde indica el paso elegido. Si aparece en rojo, otra pantalla de Windows ocupa parte de ese borde. Reduce el tramo o elige otro. Para reordenar los monitores conectados a la PC, usa **Pantallas Windows** y regresa a MatePC. El mapa vuelve a leer la disposición al recuperar el foco. Las pantallas remotas usan dimensiones provisionales hasta conectar.

### Teclas rápidas

- **Ctrl + Alt + F9** cambia entre la PC y la laptop desde el teclado de la PC cuando el control está activo. Suelta los botones del mouse antes de cambiar.
- **Ctrl + Alt + F10** detiene la sesión de control. Cada equipo puede ajustar su propia tecla de parada.
- En **Preferencias** se puede cambiar la tecla de función entre F1 y F11. Los dos atajos de la PC deben ser distintos. Si Windows ya reservó uno, elige otra tecla. Se guardan con el perfil de reconexión.

## Inicio con Windows y bandeja

La opción **Preferencias → Iniciar en la bandeja al entrar en Windows** está desactivada por defecto. Se configura por separado en cada equipo. Al marcarla, la aplicación crea un acceso directo llamado **MatePC - Inicio.lnk** en la versión instalada o **MatePC.lnk** en la portátil en la carpeta Inicio del usuario con el argumento **--tray**. Al desmarcarla, elimina ese acceso directo. Al activar el inicio para otra modalidad, la aplicación pide confirmación antes de sustituir un acceso de inicio que reconoce como propio. Puedes revisar la carpeta con **Win + R** y **shell:startup**.

El inicio automático abre la aplicación en el área de notificaciones. Para que ambos equipos también se conecten solos, configura el vínculo y la reconexión en los dos. Si abres de nuevo el ejecutable en la misma sesión de Windows se restaura la ventana existente. Cierra las versiones anteriores antes de actualizar.

| Acción | Resultado previsto |
| --- | --- |
| Minimizar | Oculta la ventana y mantiene la sesión activa. Busca el icono de los dos monitores junto al reloj, también entre los iconos ocultos. |
| Doble clic en el icono | Vuelve a mostrar la ventana. |
| Clic derecho | Muestra el estado, el RTT y las funciones activas. Permite acceder a Preferencias y revisar archivos pendientes. |
| Pausar mouse y teclado | Libera el control remoto en ambos equipos. El audio, el texto y los archivos pueden seguir activos. Para reanudar, usa el menú del mismo equipo que solicitó la pausa. Si ambos la activaron, reanuda en ambos. |
| Parar audio o Parar texto | Cierra el canal elegido y cancela la reconexión local. |
| Desconectar o Cancelar reconexión | Equivale a pulsar **Detener**. Conserva el vínculo y deja abierta la aplicación. |
| Salir de MatePC o cerrar con la X | Cierra la aplicación y sus conexiones. Mantiene el inicio con Windows si lo activaste. |

Mientras el control está pausado localmente se retira el perfil de reconexión del disco. Al reanudar durante la misma sesión vuelve a guardarse si seguía activo. Si cierras la aplicación o se pierde la conexión durante la pausa, tendrás que iniciar manualmente en ese equipo.

Las solicitudes de archivos recibidas en la bandeja requieren aprobación. Si Windows oculta el aviso, abre **Revisar archivos pendientes** desde el menú del icono. No se aceptan automáticamente.

## Primera prueba entre equipos

1. Instala MatePC o copia la versión portátil en los dos equipos Windows con .NET Framework 4.8. Usa la misma versión en ambos y una red privada de confianza. Ejecuta sin privilegios de administrador.
2. En la PC elige **PC principal** y la IPv4 del adaptador conectado a tu red. Deja las casillas de texto, archivos, audio y control sin marcar para la vista previa. Pulsa **Iniciar**. Si Windows pregunta por el firewall, permite solo redes privadas. No abras puertos en el router.
3. En la laptop selecciona **Laptop**, deja las casillas de texto, archivos, audio y control sin marcar, comprueba la IPv4 detectada o escríbela manualmente e introduce la clave temporal completa. Pulsa **Iniciar**. El punto debe seguir al mouse al moverlo sobre el dibujo de la PC. La aplicación solo abre una instancia por usuario y sesión de Windows.
4. Pulsa **Detener** en la PC. Para la siguiente sesión temporal usa la nueva clave. Si ya existe un vínculo, actívalo en ambos equipos. Marca **Mouse y teclado** en ambos equipos. En la PC configura el lado y el tramo compartido en **Pantallas**. Pulsa **Iniciar** en la PC y después en la laptop con la clave actualizada.
5. Deja MatePC en primer plano durante la primera prueba. Sin presionar botones, detén el puntero un instante en el borde exterior elegido. Una ventana azul en la PC indica que el mouse y el teclado están en la laptop. Haz clic en el Bloc de notas de la laptop y escribe «¡Hola, señor!». Prueba Mayús, Ctrl+A y las flechas. Para volver cruza el borde opuesto de la laptop sin arrastrar.
6. Por defecto, **Ctrl + Alt + F10** en cualquiera de los equipos desconecta la sesión. Si tu teclado usa las teclas de función para multimedia puede requerir Fn. También puedes usar **Detener** con el panel táctil de la laptop.

## Recordar u olvidar un equipo

Actualiza los dos equipos a **1.0 RC1**. Esta versión cambia el protocolo y requiere una versión compatible en ambos extremos. Deja **Recordar equipo** desmarcado para la prueba temporal. La vinculación es opcional.

1. Elige **PC principal** en la PC y **Laptop** en la laptop. Activa **Recordar equipo** en los dos. Selecciona las mismas funciones. Para vincular sin compartir datos personales puedes dejar desactivados el control, el audio, el texto y los archivos.
2. Pulsa **Iniciar** en la PC. En la laptop verifica la IPv4, introduce la clave temporal de la PC y pulsa **Iniciar**.
3. Compara el código que aparece en las dos ventanas. Si coincide y reconoces ambos equipos, confirma en las dos pantallas. Si no coincide o la solicitud es inesperada, elige **No**. La espera de la otra confirmación tiene un límite de dos minutos.
4. En sesiones posteriores deja marcada **Usar vínculo guardado** en los dos. Comprueba el identificador, selecciona las funciones e inicia en cada equipo. Ya no hace falta copiar la clave. El vínculo sigue siendo válido si cambia la IP. La opción de reconexión se describe a continuación.
5. Para una sesión temporal con otro equipo desmarca **Usar vínculo guardado**. Para sustituir el vínculo, detén la sesión y pulsa **Olvidar equipo** en cada dispositivo. Esta acción elimina la credencial local del rol seleccionado. Si solo un equipo conserva el vínculo, olvídalo ahí antes de emparejar de nuevo.

La aplicación admite un vínculo por rol y por usuario de Windows. La aplicación guarda una credencial aleatoria distinta de la clave temporal mediante DPAPI de Windows para el usuario actual en **%LOCALAPPDATA%\MatePC\Trust**. El identificador visible es una huella abreviada. No copies los archivos de confianza entre equipos. Si el perfil de Windows cambia o el guardado se interrumpe, puede ser necesario olvidar el vínculo y crearlo de nuevo.

## Reconexión automática

En ambos equipos activa **Recordar equipo** al vincular por primera vez o **Usar vínculo guardado** si ya están vinculados. Antes de iniciar, selecciona **Reconectar al abrir y tras cortes**. Para admitir cambios de dirección deja activados los anuncios en la PC y la detección en la laptop. Esta función es opcional y requiere IPv4 privada.

Tras establecer la sesión se guarda un perfil local protegido con DPAPI en **%LOCALAPPDATA%\MatePC\resume.bin**. Contiene el identificador del vínculo, el rol, los permisos elegidos, el monitor, el lado y el tramo de paso, los atajos, el volumen al conectar y la configuración de red. Elige únicamente las funciones que quieras reactivar, incluido el audio o el portapapeles si los marcas.

| Situación | Comportamiento previsto |
| --- | --- |
| Abrir la aplicación con perfil guardado | Se recuperan las opciones y se programa un intento tras tres segundos. El inicio de la aplicación con Windows se configura por separado. |
| Pérdida de conexión | Al detectar un error de transporte se liberan las entradas y se reintenta tras 2, 4, 8, 16 y luego 30 segundos. Una transferencia interrumpida requiere volver a enviar los archivos. |
| Cambio de IPv4 | La PC espera en el mismo adaptador. Con detección activa, la laptop espera un anuncio autenticado antes de elegir la IP. Sin detección reutiliza la última IP configurada. |
| Cerrar la ventana | Se interrumpe la sesión. Si había un perfil de reconexión, se conserva para la próxima apertura. |
| Pulsar **Detener** o usar **Ctrl + Alt + F10** con control activo | Se cancelan los reintentos y se quita el perfil local de reconexión. Se conserva la vinculación. |
| Pulsar **Parar audio** o **Parar texto** | Se desactiva la reconexión local para que la función detenida no se reactive por sorpresa. Las demás funciones siguen disponibles durante esa sesión. |
| Bloquear o suspender Windows | Se cierra la sesión en ese dispositivo y se quita su perfil de reconexión. Tras desbloquear, revisa las funciones y pulsa **Iniciar**. Si quieres nuevos reintentos, vuelve a marcar la opción. |
| Vínculo distinto o autenticación rechazada | Se detienen los intentos automáticos. Comprueba el vínculo y las opciones en ambas pantallas. |

Cada equipo gestiona sus reintentos. Para desactivarlos por completo, pulsa **Detener** en ambos. Si la red bloquea los anuncios, detén la espera e inicia manualmente por IP. Si cambias de adaptador en la PC, vuelve a elegir su dirección y establece una sesión nueva.

## Detección de la PC en la red local

En la **PC principal**, elige la IPv4 del adaptador que conecta ambos equipos. Con **Anunciar PC en red local** marcado, pulsa **Iniciar**. La PC anuncia su disponibilidad cada dos segundos mientras espera a la laptop. La señal se limita a la subred de la IPv4 privada seleccionada.

En la **laptop**, deja activa **Detectar PC en red local**. Si aparece una sola PC, la aplicación completa el campo **IPv4 de la PC**. Si hay varias, abre la lista y elige la que coincide con tu PC. Las entradas dejan de aparecer en la lista tras unos siete segundos sin anuncios. Puedes escribir la dirección manualmente aunque esté activada la detección.

Comprueba que la IP coincide con la pantalla de la PC antes de introducir la clave. Un anuncio básico de disponibilidad puede ser imitado. Con vínculo activo, la PC añade un valor aleatorio y un código HMAC asociado a la IP de origen. La laptop usa esa comprobación para elegir el destino al reconectar. Los anuncios no incluyen nombres de equipo, claves ni datos del portapapeles. La detección no autoriza una conexión. El modo de vinculación y las funciones seleccionadas deben coincidir en ambos equipos.

Si no aparece la PC, revisa que los dos dispositivos compartan subred, que la PC esté esperando y que el adaptador seleccionado sea el correcto. Los anuncios usan UDP 48532 y la sesión usa TCP 48531. Si la red bloquea la difusión, desmarca la detección y escribe la IP manualmente. No hace falta abrir puertos en el router. Usa estas funciones en una red privada de confianza.

## Audio de la laptop a la PC

1. Cierra la versión anterior en los dos equipos. Abre **MatePC** en ambos. Selecciona los audífonos en la PC como salida predeterminada de Windows antes de conectar.
2. Marca **Audio de laptop** en los dos equipos. Puedes activar también **Mouse y teclado**. Las opciones de audio, control, texto y archivos deben coincidir en ambos extremos. Solo la PC configura el lado de la laptop.
3. Inicia primero la PC. En la laptop confirma la IPv4 y usa el vínculo guardado o la nueva clave temporal. Comprueba los estados **Enviando** y **Recibiendo**. Usa únicamente una red privada de confianza.
4. Reproduce música a volumen bajo en la laptop. Ajusta el deslizador **Laptop** en la PC. Ponlo en cero y súbelo de nuevo para confirmar el origen. Verifica que se siga oyendo el audio propio de la PC. Esta prueba solo confirma el audio remoto si escuchas por los audífonos conectados a la PC.
5. Prueba **Parar audio**. Debe terminar la transmisión y conservar el control del mouse si estaba activo. Para reactivar el audio, detén la sesión completa y vuelve a conectar con la clave nueva. El atajo de emergencia está disponible solo en modo de control. **Detener** siempre cierra la sesión completa.

La captura incluye la mezcla de la salida multimedia predeterminada de la laptop, incluidas notificaciones y voces de aplicaciones. No abre el micrófono ni guarda grabaciones. La laptop puede seguir sonando. Silenciar su salida puede afectar la captura. El volumen de la PC en cero mantiene activa la transmisión. Usa **Parar audio** para dejar de compartir.

Si falta sonido, revisa que la aplicación de música use la salida predeterminada y vuelve a conectar tras cambiar de dispositivo. Para evitar realimentación usa dos equipos diferentes. La aplicación transmite PCM estéreo de 16 bits, unos 1,6 Mb/s a 48 kHz. En mezclas multicanal solo toma los dos primeros canales. El modo de audio utiliza otra conexión TCP al mismo puerto 48531 con una clave derivada de la sesión.

## Texto compartido

Usa la versión 1.0 RC1 en ambos equipos. Antes de iniciar, marca **Portapapeles** en la PC y la laptop. El intercambio se puede usar sin control remoto y sin audio. Al aparecer **Texto activo**, copia con Ctrl+C en un equipo y pega con Ctrl+V en el otro. El texto recibido sustituye el portapapeles de destino sin pegarse automáticamente en la aplicación.

- Solo se comparten copias nuevas de texto plano de hasta 1 MiB en UTF-8. El texto se envía sin formato ni imágenes incrustadas. Los archivos se gestionan en un panel separado. Si hay varias copias rápidas se conserva la más reciente. Ante cambios simultáneos con igual contador se prioriza la PC.
- **Parar texto** cierra ese canal en ambos extremos. Para reactivarlo vuelve a conectar. Detener el canal no borra lo recibido ni el historial que Windows pueda conservar.
- Toda copia compatible se envía, incluso con el cursor en la pantalla local. La aplicación omite los formatos de exclusión que reconoce, pero no puede identificar todos los secretos. Desactiva el intercambio antes de copiar contraseñas, códigos o información privada.
- El canal de texto utiliza otra conexión cifrada al puerto TCP 48531 con una clave derivada de la sesión. MatePC no escribe el contenido en archivos de registro.

## Transferir archivos

1. Usa **MatePC** en los dos equipos. Activa **Archivos** en ambos antes de iniciar. Es independiente del intercambio de texto. Entra en la sección **Archivos** del menú lateral.
2. En el Explorador del equipo emisor selecciona los archivos y pulsa **Ctrl+C**. En MatePC pulsa **Enviar copia**. También puedes arrastrarlos desde el Explorador al panel de archivos del mismo equipo. Solo entonces se comunican los nombres y el tamaño al receptor.
3. En el receptor revisa el listado, el total de bytes y la ruta. Pulsa **Aceptar** para recibir el contenido o **Cancelar** para rechazarlo. Durante la transferencia ambos equipos pueden cancelar. Espera a que termine el envío antes de iniciar otro.
4. La aplicación guarda los archivos en una carpeta nueva dentro de **Documentos\MatePC\Recibidos** y coloca sus rutas en el portapapeles de Windows. Abre la carpeta de destino en el Explorador y pulsa **Ctrl+V**. Si copiaste otra cosa, pulsa **Copiar recibidos** durante la misma sesión para recuperar la última selección.
5. La carpeta de recepción conserva su copia después de pegar. Puedes eliminarla manualmente cuando hayas comprobado el resultado. Si Documentos está sincronizado con la nube, también podría sincronizarse esta carpeta. La aplicación no abre los archivos recibidos.

Cada lote acepta de 1 a 32 archivos locales con nombres distintos de hasta 140 caracteres, sin carpetas ni enlaces, y hasta 4 GiB en total. El destino debe admitir la marca de procedencia de Windows, por ejemplo NTFS. El receptor usa nombres temporales y creación exclusiva. Si cancelas, intenta limpiar el lote parcial. Un cierre forzado puede dejar archivos temporales. El Explorador gestiona cualquier conflicto de nombres al pegar en otra carpeta.

El envío usa una conexión adicional cifrada al puerto TCP 48531, con una clave derivada de la sesión y bloques autenticados de hasta 256 KiB. Si se corta la conexión, reinicia la sesión y vuelve a enviar. No hay reanudación parcial. El envío por el borde tiene un destino distinto, descrito a continuación.

### Arrastrar archivos al escritorio del otro equipo

1. Abre la versión 1.0 RC1 en ambos equipos. Marca **Archivos** y **Mouse y teclado** en los dos. En la PC indica el lado y el tramo en **Pantallas**. El borde de la laptop se configura en el lado opuesto.
2. Arrastra uno o varios archivos locales desde el Explorador o el escritorio. Mantén el botón izquierdo al acercarte al borde compartido. Aparecerá una franja en el tramo elegido. Al colocar los archivos encima, el otro equipo mostrará un aviso en la posición relativa correspondiente.
3. Suelta sobre la franja para solicitar la copia. Para desistir antes de soltar, retira el puntero de la franja o pulsa Esc. Los archivos originales se conservan.
4. En el receptor revisa los nombres, el tamaño y la ruta. Elige **Aceptar** o **Cancelar**. Al aceptar, los archivos se guardan en una carpeta nueva del escritorio llamada **MatePC - fecha-hora-identificador**. El escritorio puede estar sincronizado con la nube.
5. Esta modalidad mantiene el portapapeles actual. Si quieres otra copia en una carpeta concreta, pulsa **Copiar recibidos** y pega allí. No hay entrega directa dentro de aplicaciones ni carpetas remotas. El envío habitual desde el panel sigue usando Documentos.

La franja se habilita mientras el canal de archivos está libre. Si no aparece, usa **Enviar copia**. Los límites de tamaño, la validación de nombres y la marca de procedencia son los mismos que en el envío por panel.

## Teclado

Solo se envían las teclas dirigidas a la ventana azul mientras tiene el foco y controla el mouse. Al regresar o desconectar se intenta liberar las teclas pulsadas. No se guardan pulsaciones. La laptop interpreta las teclas físicas con su propia distribución. Si los símbolos no coinciden, selecciona la misma distribución en ambos equipos con Win + Espacio antes de conectar. Windows puede reservar algunos atajos. El intercambio de texto requiere su propia autorización.

## Límites de la beta

- Se admiten hasta 16 monitores de la PC y la pantalla principal de la laptop. Reinicia la sesión si cambia la disposición de Windows. Las ventanas abiertas pertenecen a su equipo original.
- Windows puede impedir que la ventana azul tome el foco si otra aplicación está activa. En ese caso haz clic en MatePC y vuelve a intentar el cruce. La pérdida de captura puede terminar la sesión. Evita probar con aplicaciones elevadas o durante una tarea delicada.
- Si falla la conexión, comprueba IP, modo, clave y TCP 48531 en la red privada. Una red de invitados puede aislar equipos. En modo temporal usa la nueva clave tras un fallo. En modo vinculado verifica que ambos equipos muestren el mismo identificador.
- El protocolo experimental autentica el inicio de cada canal con una clave compartida y desafíos de sesión. La PC envía la huella SHA-256 de un certificado temporal por ese enlace autenticado. La laptop comprueba la huella durante la negociación TLS 1.2. Ambos extremos repiten la autenticación dentro de TLS antes de compartir datos. Los mensajes mantienen su cifrado y firma HMAC. No se instala una autoridad raíz ni se ofrece una conexión alternativa sin TLS. Sin auditoría independiente ni validación de esta versión en hardware. No se transmite vídeo.
- En modo real se intercambian confirmaciones y se intenta liberar el mouse al perder conexión. El movimiento ya se confirmó entre ambos equipos. Falta medir la recuperación y comprobar los clics y la rueda.

## Plan de trabajo

Al terminar cada punto, marcar la casilla, tachar el texto y anotar la evidencia en el historial. Separar la implementación de la prueba física. Si falla una prueba, mantenerla abierta y registrar el problema. Las versiones futuras indican el orden previsto.

### 0.1 a 0.3 · Conexión y control

- [x] ~~Conectar por IPv4 con clave temporal y vista previa.~~
- [x] ~~Autenticar ambos extremos y cifrar los mensajes de la sesión.~~
- [x] ~~Elegir izquierda o derecha y ajustar la altura del cursor entre resoluciones.~~
- [x] ~~Confirmar en los dos equipos que el mouse de la PC mueve el puntero de la laptop.~~
- [x] ~~Implementar clics, arrastre dentro de la laptop y rueda vertical.~~
- [x] ~~Enviar teclas solo con la ventana de control activa y liberar modificadores al salir.~~
- [x] ~~Añadir el atajo de emergencia Ctrl + Alt + F10.~~
- [ ] Verificar en la laptop clics, rueda, escritura en español, teclas repetidas y atajos de edición.
- [ ] Probar retorno con Mayús pulsada, desconexión de emergencia y corte de red durante un arrastre. Medir si se recupera el control en menos de un segundo.

### 0.4 · Audio compartido

- [x] ~~Consultar la salida predeterminada, leer su formato de mezcla e inicializar WASAPI loopback en la laptop.~~
- [x] ~~Añadir un permiso de audio independiente en ambos equipos, con indicador visible y botón para detenerlo.~~
- [x] ~~Implementar la captura de la mezcla de salida de la laptop con WASAPI loopback.~~
- [ ] Confirmar sonido real, silencio, pausa y reanudación en dos equipos.
- [x] ~~Implementar un canal de audio cifrado vinculado a la sesión, con reproducción limitada y un hilo independiente del mouse.~~
- [x] ~~Implementar reproducción compartida en la salida predeterminada de la PC con conversión de frecuencia de Windows y volumen de la señal recibida.~~
- [ ] Comprobar la mezcla con sonido local en los audífonos de la PC.
- [x] ~~Implementar volumen y silencio por sesión de audio local y volumen independiente de la señal remota.~~
- [ ] Evaluar cómo evitar la reproducción duplicada en la laptop sin cortar la señal enviada.
- [ ] Probar música de la laptop y audio simultáneo de la PC durante 30 minutos por WiFi y Ethernet. Registrar cortes, consumo y retardo con una meta inicial menor de 100 ms.
- [ ] Comprobar desconexión de audífonos, cambio de dispositivo y cierre de la sesión sin audio residual.

### 0.5 · Portapapeles y archivos

- [x] ~~Implementar el intercambio opcional de texto en ambos sentidos, con canal cifrado, control de versiones y parada independiente.~~
- [ ] Validar al final tildes, emojis, saltos de línea, Ctrl+C y Ctrl+V en ambos sentidos, copias simultáneas, límite de tamaño y ausencia de reenvíos en bucle.
- [ ] Confirmar que no se comparte el contenido anterior al inicio, que los formatos excluidos se omiten y que detener el texto mantiene el audio y el control.
- [x] ~~Implementar Ctrl+C, Enviar copia, aceptación, destino visible, progreso, cancelación y Ctrl+V desde una carpeta nueva por envío.~~
- [x] ~~Permitir arrastrar archivos locales al panel de envío de MatePC.~~
- [ ] Validar envío en ambas direcciones, rechazo, cancelación, archivos vacíos, Unicode, archivos grandes, nombres duplicados y cortes de red. Comparar hashes SHA-256 de origen y destino.
- [x] ~~Implementar arrastre al borde compartido en ambas direcciones, aviso en destino y entrega al escritorio con aceptación.~~
- [ ] Probar la franja en ambos sentidos con la laptop a izquierda y derecha, escalas diferentes, cancelación y retorno del mouse. Comprobar que se conservan los originales y el portapapeles.
- [ ] Ampliación opcional para soltar en una carpeta o aplicación concreta del otro equipo.

### 0.6 · Dispositivos de confianza

- [x] ~~Implementar detección de PC disponibles en la subred y conservar la conexión manual por IP.~~
- [ ] Validar al final detección por WiFi y Ethernet, varias PC, desaparición de entradas, IP manual, UDP bloqueado y rechazo de clave incorrecta.
- [x] ~~Integrar TLS, verificación de huella, autenticación de ambos extremos y aprobación bilateral del vínculo.~~
- [ ] Validar al final la negociación TLS de los cuatro canales, rechazar certificados inesperados, claves incorrectas y cancelaciones en cada extremo.
- [x] ~~Implementar persistencia con DPAPI por usuario y rol y añadir Olvidar equipo.~~
- [ ] Validar persistencia tras reinicio, cambio de IP, eliminación local, recuperación ante fallo de guardado y nueva vinculación.
- [x] ~~Implementar perfil opcional de reconexión, reintentos progresivos y anuncios autenticados para cambios de IP.~~
- [x] ~~Implementar cierre de sesión al bloquear o suspender Windows y reanudación manual.~~
- [ ] Verificar al final cortes de WiFi, cambio de IP, reinicio en ambos órdenes, anuncios de equipos ajenos, bloqueo, suspensión, parada manual y cancelación de reintentos.

### 0.7 · Interfaz gráfica

- [x] ~~Mostrar los monitores detectados y mover la laptop en el mapa. Abrir la configuración de Windows para reordenar monitores físicos.~~
- [x] ~~Implementar cruce horizontal y vertical por tramos y adaptar la franja de archivos a los cuatro lados.~~
- [x] ~~Reunir estado, RTT, permisos, mezclador, transferencias y preferencias en la ventana principal.~~
- [x] ~~Añadir atajos configurables para cambiar de equipo y detener la sesión.~~
- [ ] Revisar interfaz con varias escalas y resoluciones, monitores desalineados, tramos bloqueados, escalado del puntero, atajos ocupados, RTT y mezclador. Verificar que los controles locales y remotos funcionen de forma independiente.

### 0.8 · Uso diario

- [x] ~~Implementar el inicio opcional al entrar en Windows y restaurar la instancia existente.~~
- [x] ~~Implementar bandeja, estado de las funciones, pausa del control, desconexión y salida completa.~~
- [ ] Validar inicio y desactivación del acceso directo, doble apertura, minimización, pausa desde ambos equipos, teclas retenidas, avisos de archivos y cierre completo.
- [ ] Probar encendido de los equipos en distinto orden y recuperación tras suspensión sin volver a escribir la clave.

### 1.0 · Distribución estable

- [x] ~~Renombrar a MatePC la aplicación, el proyecto de instalación y la documentación.~~
- [x] ~~Preparar instalador por usuario, actualización, reparación y desinstalación con borrado opcional de credenciales.~~
- [ ] Probar instalación limpia, migración de portátil, actualización desde una versión MSI anterior cuando esté disponible, reparación y las dos opciones de desinstalación. Verificar accesos, inicio automático y conservación de archivos recibidos.
- [ ] Revisar permisos, cifrado, gestión de errores y consumo de recursos.
- [ ] Ejecutar la prueba completa en los dos equipos, documentar compatibilidad y publicar la guía de la versión estable.

### Ampliaciones sin versión asignada

- [ ] Compartir el micrófono de la PC con la laptop mediante autorización independiente e indicador de uso.
- [ ] Añadir un modo de juego que bloquee el cruce accidental del puntero.
- [ ] Permitir suspensión y apagado remoto con confirmación.
- [ ] Mostrar CPU, memoria, GPU y temperatura cuando existan sensores disponibles.
- [ ] Unificar notificaciones con filtros por aplicación y opciones de privacidad.
- [ ] Conectar más equipos y distribuir el control entre cuatro o más pantallas.

## Historial de comprobaciones

| Versión | Resultado |
| --- | --- |
| 0.1–0.2 | Pruebas locales del enlace y la geometría. Se confirmó la conexión y el movimiento del puntero en la laptop. |
| 0.3 | Pruebas locales de códigos de tecla, repetición, liberación de modificadores, mensajes cifrados y vista previa. Queda pendiente la prueba de escritura entre equipos. |
| 0.4 en desarrollo | El 17 de diciembre de 2026 la laptop aceptó WASAPI loopback a 48 000 Hz, 2 canales y 32 bits. El búfer asignado fue de 4800 cuadros. La prueba no inició captura ni midió latencia. |
| 0.4 beta | 100 bloques estéreo sintéticos verificados por TCP local cifrado, control independiente, escala de volumen, rechazo de modos distintos y protección contra audio en la misma PC. WASAPI reprodujo silencio a 44,1 y 48 kHz en la laptop. No se ha validado el audio real entre equipos. |
| 0.5 beta | Compilación de la sincronización de texto. Pruebas automáticas y físicas aplazadas hasta el final. |
| 0.5.1 beta | Compilación del canal de archivos y del panel de transferencias. Sin ejecutar pruebas. |
| 0.5.2 beta | Compilación del arrastre por el borde al escritorio remoto. Pendiente de verificación en Windows y en dos equipos. |
| 0.6 beta | Compilación de la detección por anuncios UDP y la selección de IP. Sin pruebas de red ni ejecución de la app. |
| 0.6.1 beta | Compilación de TLS, vinculación y revocación. Pruebas funcionales aplazadas. Una prueba TLS anterior de desarrollo falló al obtener credenciales de Windows. Falta validar el nuevo flujo de certificados. |
| 0.6.2 beta | Compilación de reconexión y pausa al bloquear o suspender. No se ejecutaron pruebas funcionales. |
| 0.7 beta | Se compiló la nueva interfaz y se añadieron casos para el cruce vertical. Las pruebas y la revisión visual quedan pendientes. |
| 0.8 beta | Compilación con icono, bandeja, inicio opcional e instancia única. Sin ejecución de la aplicación ni pruebas funcionales. |
| 1.0 RC1 | Se compiló el portátil de MatePC. Device Guard bloqueó la ejecución del generador del MSI. Quedan pendientes el instalador y las pruebas integrales. |

## Desarrollo

**package.cmd** compila la aplicación sin ejecutar pruebas, genera un CAB y una base MSI mediante makecab y las API de Windows Installer, y compila el asistente con el MSI integrado. Los archivos intermedios se generan en **installer\obj**. Para una actualización mayor, conserva el identificador de familia en src/Release.cs, aumenta la versión MSI y asigna un nuevo identificador de producto. Sincroniza los nombres de los archivos en los scripts y en la documentación.

Para repetir la comprobación de audio, ejecuta [tools/audio-check.cmd](./tools/audio-check.cmd) en la terminal de Windows. Compila [AudioProbe.cs](./tools/AudioProbe.cs), consulta la salida multimedia predeterminada y libera el dispositivo. Es una herramienta independiente de la versión 0.3. No lee muestras, no usa el micrófono y no abre conexiones de red.

Ejecuta **build.cmd --compile-only** para compilar sin ejecutar pruebas. Para compilar y ejecutar las pruebas locales, usa **build.cmd** desde la carpeta del proyecto en Windows de 64 bits. Usa el compilador de .NET Framework incluido en este equipo, sin paquetes externos. Genera MatePC-1.0-RC1.exe y ejecuta tests/Checks.exe. Las pruebas usan TCP local y verifican coordenadas, firma inválida y rechazo mutuo de una clave incorrecta. La prueba adicional tests/Preview.ps1 comprueba dos formularios ocultos en la misma PC. Las pruebas locales no inyectan teclas en aplicaciones externas.

- src/App.cs contiene la interfaz, los roles y el ciclo de conexión.
- src/Link.cs contiene el protocolo de sesión de la beta.
- tests/Checks.cs contiene las pruebas de integración.

- src/Bridge.cs calcula el cruce. src/Pad.cs y src/MouseSession.cs controlan la interacción con Windows.

- src/Keyboard.cs interpreta las teclas y administra su liberación.


- src/AudioDevice.cs abre la salida de Windows con WASAPI. src/AudioPacket.cs convierte las muestras y aplica el volumen. src/AudioSession.cs administra el canal y la interfaz de audio.
- tests/AudioTests.cs forma parte de build.cmd. tests/AudioSmoke.cs prueba la inicialización local y la reproducción de silencio sin tomar muestras de la laptop.

- src/ClipboardSession.cs administra el canal de texto y los cambios simultáneos. src/WindowsClipboard.cs accede al portapapeles de Windows. src/TextChange.cs codifica y valida el texto.

- src/FilePanel.cs contiene las acciones de la ventana. src/FileSession.cs intercambia solicitudes, decisiones y bloques de datos. src/FileBatch.cs valida el lote, prepara la carpeta y gestiona los archivos parciales.

- src/DesktopDrop.cs implementa la franja de entrega y el aviso remoto. src/MouseSession.cs comunica el lado compartido y la altura del arrastre. Los nombres y contenidos viajan por el canal de archivos.

- src/LanDiscovery.cs emite y recibe anuncios de disponibilidad de MatePC. La lista de equipos se mantiene en memoria. La selección de IP es independiente de la autenticación de la sesión.

- src/SecureSession.cs prepara el certificado temporal y los canales TLS. src/Pairing.cs gestiona el consentimiento y la comparación de códigos. src/PairStore.cs guarda y elimina la credencial protegida de cada rol.

- src/Reconnect.cs gestiona reintentos, cancelación y mensajes de energía y sesión de Windows. src/ResumeProfile.cs protege la configuración y vuelve a localizar la dirección del adaptador elegido.

- src/Dashboard.cs organiza las secciones. src/Arrangement.cs dibuja y codifica la disposición de monitores, src/ScreenLayout.cs gestiona la configuración y el RTT, y src/Mixer.cs controla las sesiones de sonido locales.

- src/Tray.cs gestiona el icono, el menú y los avisos. src/LoginShortcut.cs gestiona el acceso directo del usuario. src/App.cs coordina la instancia única mediante un evento local de Windows. src/MatePC.ico se integra al compilar.

- installer/Package.cs construye el MSI por usuario. installer/Setup.cs ofrece instalación y mantenimiento. src/UserData.cs centraliza las rutas de los datos locales.
