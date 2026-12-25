# Sainziviwer

Panel **local** para ver todos tus canales de YouTube en un sitio: ingresos, RPM y CPM, visualizaciones,
horas vistas, suscriptores, vídeos y un modo «en directo». Funciona en el navegador del PC y del móvil.

- **Sin cuentas ni servidores**: la app se ejecuta en tu ordenador. Los canales se conectan con el botón
  **«Continuar con Google»** y los accesos se guardan cifrados en tu equipo (carpeta `Configuracion`).
- **Sólo lectura**: pide a Google los permisos `youtube.readonly`, `yt-analytics.readonly` y
  `yt-analytics-monetary.readonly`. No puede subir, borrar ni cambiar nada de tus canales.
- Varios canales y cuentas de marca a la vez.

![Panel con los ingresos de tres canales](capturas/inicio.png)

| | |
|---|---|
| ![Página de un canal](capturas/canal.png) | ![Todos los vídeos](capturas/videos.png) |
| ![Meses y años](capturas/meses.png) | ![En directo](capturas/directo.png) |
| ![Canales conectados](capturas/cuentas.png) | ![Panel en tema oscuro](capturas/inicio-oscuro.png) |

<img src="capturas/movil.png" width="300" alt="El panel en el móvil">

Los canales, vídeos y cifras de las capturas son inventados: salen del modo demo.

## Qué enseña

| Página | Contenido |
|---|---|
| Panel | Ingresos, previsión del mes, RPM, CPM, visualizaciones, horas, suscriptores, me gusta, comentarios y compartidos, con comparación con el periodo anterior y gráficas diarias |
| En directo | Visitas por minuto y por hora, suscriptores y últimos vídeos (contadores públicos cada minuto) |
| Vídeos | Todos los vídeos de cada canal: visitas, ingresos, horas, suscriptores ganados, me gusta y comentarios; búsqueda, Shorts y orden |
| Meses y años | Todos los meses y años desde que se creó cada canal |
| Canal | Detalle de un canal: mejores vídeos, fuentes de tráfico, países y dispositivos |

## Requisitos

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Un proyecto de Google Cloud (gratis) con un cliente OAuth de tipo **Aplicación de escritorio**:
  1. En [console.cloud.google.com](https://console.cloud.google.com/projectcreate) crea un proyecto.
  2. Activa **YouTube Data API v3** y **YouTube Analytics API**.
  3. En «Google Auth Platform» configura la pantalla de consentimiento (Externo) y añade tu correo como usuario de prueba.
  4. Crea un cliente OAuth «Aplicación de escritorio» y descarga su JSON.

## Arrancar

```
cd YouTubeIngresos
dotnet run
```

Abre <http://localhost:5090>. La primera vez la app te pide el JSON del cliente de Google
(o déjalo como `client_secret….json` en la carpeta de la app y se carga solo). Después pulsa
**Continuar con Google**, elige la cuenta y el canal, y repite para cada canal.

Para verlo desde el móvil en la misma red, arranca con `dotnet run --urls http://0.0.0.0:5090`
(el login con Google tiene que hacerse desde el PC: Google sólo devuelve a `127.0.0.1`).
Ojo: la app no tiene usuario ni contraseña, así que cualquiera conectado a tu misma wifi podrá verla mientras esté así.

## Probar la demo

Para verla sin conectar ninguna cuenta, con tres canales inventados:

```
cd YouTubeIngresos
dotnet run -- --demo --urls http://localhost:5091
```

Abre <http://localhost:5091>. También vale poner `"Demo": true` en `appsettings.json`
y arrancar con `dotnet run --urls http://localhost:5091`.
La demo no se conecta con Google ni toca `Configuracion/` ni `Datos/`: usa una carpeta temporal que se borra al cerrarla.

## Privacidad

- `Configuracion/` (accesos cifrados con la protección de datos de Windows/ASP.NET) y `Datos/` (caché de estadísticas)
  nunca se suben al repositorio (`.gitignore`).
- La app sólo habla con las APIs de Google. No carga fuentes ni scripts de terceros.
- Mientras el proyecto de Google Cloud esté en modo **Prueba**, Google caduca los accesos a los 7 días; si un canal
  sale como «hay que reconectar», vuelve a conectarlo.

Este proyecto no está afiliado a YouTube ni a Google. Usa los Servicios de la API de YouTube; al usarlo aceptas las
[Condiciones del Servicio de YouTube](https://www.youtube.com/t/terms) y la
[Política de Privacidad de Google](https://policies.google.com/privacy).

## Autor

Hecha por **@sainzgameryt** (Víctor Sainz)
· YouTube: <https://www.youtube.com/channel/UCb24wrZoiqMG1btQRpYkEJg>
· LinkedIn: <https://www.linkedin.com/in/victorsainz/>
· Contacto: <https://github.com/vsaainz>
