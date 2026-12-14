# Legends Acends v1

Juego de acción y exploración en tercera persona para Windows. Creado íntegramente por **Jhon Elmeth Quiroz Rocha**.

## Abrir el proyecto

Usa Unity **6000.5.5f1** con el módulo de compilación para Windows. Abre esta carpeta desde Unity Hub y espera a que se resuelvan los paquetes. El primer inicio necesita conexión. Conserva la carpeta `LocalPackages` junto a `Packages`.

Abre [Menu_Inicio](Assets/_LegendsAscend/Scenes/Menu_Inicio.unity) y pulsa Play. La segunda escena, [Asteria_Mundo](Assets/_LegendsAscend/Scenes/Asteria_Mundo.unity), contiene los tres mundos y la campaña.

## Controles

| Entrada | Acción |
| --- | --- |
| WASD y ratón | Moverse, mirar y apuntar |
| Ctrl | Alternar entre caminar y correr |
| Espacio | Saltar. Ren puede volver a saltar en el aire y Zoe tiene un salto |
| Q | Impulso |
| Clic izquierdo | Atacar |
| 1 y 2 | Alternar entre combate y poder de Ren |
| Z, X, C y V | Usar las habilidades disponibles |
| I | Abrir el mapa. Haz clic en un destino para guiarte |
| E | Interactuar y encender llamas |
| Alt | Elegir héroe cuando la misión lo permita |
| Esc | Pausar y ajustar los gráficos o el límite de FPS |

Los gráficos arrancan en bajo. El límite se puede ajustar a 60, 90 o 120 FPS.

## Compilar en Windows

En Build Profiles selecciona Windows x64. Mantén el menú primero y Asteria en segundo lugar. También puedes ejecutar en PowerShell desde la raíz del proyecto lo siguiente.

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.5.5f1\Editor\Unity.exe" -batchmode -quit -projectPath (Get-Location).Path -executeMethod LegendsAscend.EditorTools.DemoWindowsBuild.Run
```

El script guarda la distribución en `Builds/Legends Acends v1` y evita sobrescribirla. Distribuye toda la carpeta del juego.

Esta edición conserva los recursos y el código necesarios para jugar. Las referencias de producción, capturas, escenas de ensayo y cachés locales quedan fuera. Los archivos de terceros mantienen sus respectivas licencias.
