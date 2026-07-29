# FluentFlyout - Reproductor de Música Moderno

![.NET](https://img.shields.io/badge/.NET-10.0-purple.svg?logo=dotnet&logoColor=white)
![Plataforma](https://img.shields.io/badge/Plataforma-Windows%2011%20%7C%2010-blue.svg?logo=windows&logoColor=white)
![Licencia](https://img.shields.io/badge/Licencia-GPL--3.0-green.svg)

## 🎵 Descripción

**FluentFlyout** es un reproductor de música local y controlador de sesiones multimedia para Windows, diseñado con los principios de **Fluent Design** de Microsoft. Ofrece una experiencia visualmente impresionante y fluida con efectos de **Mica** y **Acrylic**, integrándose perfectamente con la estética de Windows 11 y Windows 10.

La aplicación no solo funciona como un reproductor de música interno con soporte para múltiples formatos y gestión de biblioteca, sino que también actúa como un controlador universal para cualquier sesión de medios activa en el sistema (Spotify, YouTube, navegadores, etc.) a través de los **Global System Media Transport Controls (GSMTC)**.

> [!NOTE]
> Este proyecto es una evolución y mejora de [unchihugo/FluentFlyout](https://github.com/unchihugo/FluentFlyout), extendido con reproductor local, escáner de biblioteca, visualizador de audio en la barra de tareas, ecualizador de 10 bandas y una arquitectura MVVM limpia con inyección de dependencias.

<p align="center">
  <img src="FluentFlyoutWPF/Resources/logo-change.png" alt="Logotipo de FluentFlyout" width="180" />
</p>

---

## ✨ Características Principales

- **Diseño Premium**: Interfaz moderna con efectos de transparencia (Mica/Acrylic), gradientes dinámicos y animaciones fluidas basadas en WPF.
- **Control Universal de Medios**: Integración bidireccional y en tiempo real con el Servicio Global de Control de Transporte de Medios (GSMTC) de Windows para controlar Spotify, YouTube, navegadores y reproductores externos.
- **Ecualizador de 10 Bandas**: Procesamiento de audio integrado con ecualización de 10 bandas de frecuencia (desde 31 Hz hasta 16 kHz) con preajustes integrados (Pop, Rock, Jazz, etc.) y guardado de ganancias personalizadas.
- **Visualizador de Espectro en la Barra de Tareas**: Visualizador FFT interactivo integrado en el widget de la barra de tareas con ajustes de cantidad de barras, sensibilidad, picos de audio, efecto espejo y alineación.
- **Soporte de Formatos de Audio Avanzados**: Reproducción directa y nativa de archivos sin pérdida **FLAC**, además de **Ogg Vorbis**, **Opus**, **MP3** (NLayer), **WAV**, **AAC** y formatos estándar de Windows.
- **Gestor de Biblioteca de Música (`LibraryManager`)**: Escaneo inteligente en segundo plano, monitoreo de directorios en tiempo real con `FileSystemWatcher`, persistencia en caché local (`library.json`) y caché de portadas basada en hash MD5.
- **Letras Sincronizadas (LRC)**: Soporte para lectura e incrustación de letras en las pistas de audio, con carga de archivos de letras externos con formato `.lrc` sincronizado.
- **Internacionalización y Soporte Multi-idioma**: Traducido a múltiples idiomas (Español, Inglés, Chino, Ruso, Vietnamita, Turco, etc.) gestionado por un componente de localización dinámica.
- **Arquitectura MVVM Limpia**: Refactorización completa utilizando `CommunityToolkit.Mvvm` y contenedor de Inyección de Dependencias de Microsoft (`Microsoft.Extensions.DependencyInjection`).
- **Notificaciones "Next Up" & Teclado Multimedia**: Hooks de bajo nivel para teclas multimedia del sistema y ventanas emergentes informativas sobre la siguiente pista.

---

## 🏗️ Arquitectura y Funcionamiento Interno

### Diagrama de Arquitectura de Servicios

```mermaid
flowchart LR
    OS["Windows GSMTC · Win32"] --> EXT["Sesiones externas (Spotify/Web)"]
    DISK["Carpetas de música"] --> LIB["LibraryManager"]
    LIB --> PLAY["PlaybackService"]
    EXT --> RES["PlaybackSourceResolverService"]
    PLAY --> RES
    RES --> NP["NowPlayingViewModel"]
    NP --> PAGES["Páginas y Controles WPF"]
    SET["ISettingsService"] --> VM["ViewModels"]
    VM --> PAGES
```

### Diagrama Detallado de Capas del Sistema

```mermaid
graph TD
    subgraph "Capa de Sistema (Windows OS)"
        SMTC["Global System Media Transport Controls (GSMTC)"]
        Hooks["Win32 Keyboard & Explorer Hooks"]
        Screens["Pantallas y Monitores (DPI Aware)"]
    end

    subgraph "Capa de Servicios (Core Logic)"
        EMS["ExternalMediaService<br/>(Monitorea Spotify, Web, etc.)"]
        MPS["MusicPlayerService<br/>(Reproductor Interno)"]
        SHS["SystemHookService<br/>(Detecta teclas multimedia y volumen)"]
        HKS["HotKeyService<br/>(Global Hotkeys)"]
        SM["SettingsService<br/>(Persistencia JSON)"]
    end

    subgraph "Capa ViewModel (MVVM)"
        NPVM["NowPlayingViewModel<br/>(Estado de reproducción reactivo)"]
        USVM["UserSettings ViewModel<br/>(Configuraciones)"]
    end

    subgraph "Capa de Interfaz (UI)"
        MW["MainWindow (Flyout)<br/>Mica & Acrylic"]
        TW["TaskbarWindow<br/>Widget de barra de tareas"]
        SW["SettingsWindow<br/>Configuración avanzada"]
        NUW["NextUpWindow<br/>Notificaciones de pista"]
    end

    %% Relaciones
    SMTC --> EMS
    Hooks --> SHS
    EMS --> NPVM
    MPS --> NPVM
    SHS --> MW
    NPVM --> MW
    NPVM --> TW
    SM --> USVM
    USVM --> MW
    USVM --> SW
```

### Explicación en Profundidad

#### 1. Sincronización de Medios Híbrida

El sistema coordina fuentes de audio locales y externas mediante `PlaybackSourceResolverService`:

- Prioriza el **reproductor interno** si hay una pista de la biblioteca activa.
- Conmuta automáticamente a **sesiones externas** (como Spotify o YouTube) cuando el reproductor interno está inactivo o pausado.
- Escucha eventos del sistema para actualizar metadatos, imágenes de portada y la barra de progreso en tiempo real.

#### 2. Integración de Nivel de Sistema

La aplicación utiliza técnicas de interoperabilidad con Windows para integrarse de forma nativa:

- **Hooks de Bajo Nivel**: Mediante `SystemHookService`, intercepta teclas de volumen y multimedia para mostrar el Flyout de forma inteligente.
- **Mica y Transparencias**: Utiliza la API de composición de Windows para aplicar efectos `Mica` y `Acrylic` adaptados al tema del sistema.
- **DPI Awareness**: Cálculos precisos de posición para situar el Flyout sobre la barra de tareas en cualquier monitor y resolución.

#### 3. Ciclo de Vida del Flyout

- **Animaciones de Entrada/Salida**: Transiciones dinámicas con suavizado (`Easing`) para aparecer de forma fluida.
- **Auto-ocultado**: Monitoreo de interacción que oculta automáticamente la ventana tras un tiempo configurable.

#### 4. Gestión de Estética Dinámica

- Extracción del color dominante de la portada del álbum actual.
- Aplicación de gradientes y colores de acento dinámicos a los controles visuales.

---

## 📁 Estructura del Proyecto

El proyecto sigue una estructura estricta de Model-View-ViewModel (MVVM):

```text
FluentFlyoutWPF/
├─ Views/
│  ├─ Pages/       # Biblioteca, Inicio, Fuentes externas, Ajustes de sistema
│  ├─ Controls/    # Cola de reproducción, Selector de color, Widget de barra de tareas
│  └─ Windows/     # Ecualizador, Gestión de biblioteca, Next Up, Bloqueo de pantalla
├─ ViewModels/
│  ├─ PagesViewsModels/
│  ├─ ControlsViewsModels/
│  └─ WindowsViewsModels/
├─ Models/
│  ├─ PagesModels/
│  ├─ ControlsModels/
│  └─ WindowsModels/
├─ Services/       # Contratos y adaptadores de reproducción, sistema y ventanas
├─ Classes/        # Reproductor, biblioteca, coordinadores y utilidades
└─ Resources/      # Temas visuales, localización, iconos y convertidores XAML
```

### Convenciones de Capas MVVM

| Vista (View) | ViewModel | Modelo (Model) |
| :--- | :--- | :--- |
| `Views/Pages/HomePage.xaml` | `HomePageViewModel` | `PagesModels/HomePageModel` |
| `Views/Pages/LibraryPage.xaml` | `LibraryPageViewModel` | `PagesModels/LibraryPageModel` |
| `Views/Pages/ExternalHomePage.xaml` | `ExternalHomePageViewModel` | `PagesModels/ExternalHomePageModel` |
| `Views/Controls/PlaylistControl.xaml` | `PlaylistControlViewModel` | `ControlsModels/PlaylistControlModel` |
| `Views/Controls/ColorPickerControl.xaml` | `ColorPickerControlViewModel` | `ControlsModels/ColorPickerControlModel` |
| `Views/Windows/NextUpWindow.xaml` | `NextUpWindowViewModel` | `WindowsModels/NextUpWindowModel` |

> **Regla de Código Limpio**: Las Vistas (`Views`) contienen únicamente inicialización de UI, bindings XAML, animaciones visuales y delegación de eventos al ViewModel. La lógica de negocio, estado y servicios reside exclusivamente en ViewModels y Servicios.

---

## 🛠️ Tecnologías Utilizadas

- **Lenguaje y Runtime**: C# / .NET 10 (WPF)
- **Patrón MVVM & DI**: [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) y [Microsoft.Extensions.DependencyInjection](https://github.com/dotnet/runtime)
- **Motor de Audio**:
  - [NAudio](https://github.com/naudio/NAudio) - Motor principal de reproducción y procesamiento de audio.
  - [BunLabs.NAudio.Flac](https://github.com/BunLabs/BunLabs.NAudio.Flac) - Decodificación nativa de archivos FLAC.
  - [NAudio.Vorbis](https://github.com/naudio/NAudio.Vorbis) - Decodificación de audio Ogg Vorbis.
  - [Concentus](https://github.com/losttech/Concentus) & Concentus.Oggfile - Decodificación de audio Opus.
- **Librerías de Diseño e Interfaz**:
  - [WPF UI](https://github.com/lepoco/wpfui) - Componentes visuales y controles de diseño Fluent.
  - [MicaWPF](https://github.com/SimpLeischa/MicaWPF) - Soporte para efectos Mica y Acrylic de Windows 11.
- **Metadatos y Registros**:
  - [TagLibSharp](https://github.com/mono/taglib-sharp) - Lectura y escritura de metadatos e imágenes incrustadas.
  - [NLog](https://github.com/NLog/NLog) - Registro y monitoreo de eventos.

---

## 🚀 Compilación e Instalación

### Requisitos Previos

- **Sistema Operativo**: Windows 11 (21H2+) o Windows 10 (1809+).
- **SDK**: .NET 10.0 SDK o superior.
- **Entorno Recomendado**: Visual Studio 2022 / 2026 o VS Code.

### Compilar y Ejecutar

1. **Clonar el repositorio**:

   ```bash
   git clone https://github.com/Hugo-S-M-28/Reproductor-Musica.git
   cd Reproductor-Musica
   ```

2. **Restaurar dependencias y compilar**:

   ```bash
   dotnet restore
   dotnet build FluentFlyout.sln
   ```

3. **Ejecutar la aplicación**:

   ```bash
   dotnet run --project FluentFlyoutWPF/FluentFlyout.csproj
   ```

4. **Ejecutar la suite de pruebas unitarias**:

   ```bash
   dotnet test FluentFlyout.Tests/FluentFlyout.Tests.csproj
   ```

---

## 💡 Uso Inicial

1. Abre **Configuración** y agrega una o más carpetas de música en la gestión de biblioteca.
2. Espera a que termine el primer escaneo; las siguientes aperturas reutilizan la caché local (`library.json`).
3. En la **Biblioteca de Música**, filtra, ordena o cambia entre canciones, álbumes y artistas.
4. Usa el Flyout o las teclas multimedia para controlar la fuente activa.
5. Selecciona el modo de reproducción interno o el control de medios externos desde Configuración.

---

## ⌨️ Atajos de Teclado y Controles

FluentFlyout se puede controlar sin necesidad de mantener abierta la ventana principal:

| Acción | Comando / Tecla |
| :--- | :--- |
| **Mostrar Flyout** | Teclas multimedia del sistema (Volumen, Play/Pause) |
| **Play / Pausa** | `MediaPlayPause` o botón central |
| **Siguiente / Anterior** | `MediaNext` / `MediaPrevious` |
| **Cerrar Flyout** | Clic fuera de la ventana o tecla `Esc` |

---

## 🎨 Personalización de la Interfaz

Desde el panel de **Configuración**, se puede personalizar:

1. **Efectos de Fondo**: Elección entre Mica, Acrylic o fondo sólido.
2. **Colores de Acento**: Sincronización del color de los controles con la portada del álbum.
3. **Posición**: Ajuste de monitor y ubicación en pantalla del Flyout.
4. **Comportamiento**: Tiempo de permanencia visible del Flyout tras cambios de pista.

---

## 🙏 Reconocimiento al Creador Original y Agradecimientos

Este proyecto es una evolución y mejora de **[FluentFlyout](https://github.com/unchihugo/FluentFlyout)**, desarrollado originalmente por **[unchihugo](https://github.com/unchihugo)**.

Expresamos nuestro reconocimiento al autor original por la idea innovadora y la base técnica inicial que hizo posible este reproductor.

Agradecimientos adicionales a la comunidad de código abierto por librerías como `MicaWPF`, `WPF UI` y `NAudio`.

---

## 📄 Créditos y Licencia

- **Desarrollo del Fork**: [Hugo Sánchez Milán](https://github.com/Hugo-S-M-28).
- **Basado en el trabajo de**: [unchihugo/FluentFlyout](https://github.com/unchihugo/FluentFlyout).
- **LinkedIn**: [Hugo Sánchez Milán](https://www.linkedin.com/in/hugo-s-197b81278/)

El proyecto se distribuye bajo la licencia **[GPL-3.0](LICENSE)**.

---
*Desarrollado con ❤️ por Hugo Sánchez Milán.*
