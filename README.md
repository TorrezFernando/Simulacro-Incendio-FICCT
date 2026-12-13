# Simulacro de Incendio FICCT

Simulador en primera persona de evacuación ante incendio en el edificio de la FICCT (Unity 6000.4.9f1, URP 17.4, Input System, AI Navigation 2.0.16, uGUI).

## Cómo generar la escena y el ejecutable

1. En Unity Editor, ejecutar el menú **`FICCT -> Construir escenario`** (o por línea de comandos con `-executeMethod ConstructorFICCT.Construir`).
   - Genera de forma idempotente `Assets/Scenes/FICCT.unity`, sus materiales en `Assets/Materials/FICCT/`, el NavMesh en `Assets/Scenes/FICCT_NavMesh.asset`, y agrega la escena primera en Build Settings sin modificar `Escenario.unity`.
2. Para compilar el ejecutable Windows x64 en `Build/Simulacro.exe`, ejecutar **`FICCT -> Build Windows x64`** (o `-executeMethod BuildJuego.Windows`).

## Controles

| Acción | Tecla / Botón |
| --- | --- |
| Moverse | `W`, `A`, `S`, `D` |
| Mirar | Ratón |
| Correr | `Shift` izquierdo |
| Agacharse (el humo baja desde el techo; agachado se respira mejor) | `C` (mantener) o `Ctrl` izquierdo |
| Pausa (continuar, opciones, reiniciar, salir) | `Esc` |
| Interactuar (alarma, puerta, extintor, guiar personas, finalizar) | `E` |
| Usar extintor (mantener) | Clic izquierdo |
| Finalizar simulacro estando en el patio (si faltan misiones) | `F` |
| Reiniciar desde pantalla de resultados | Botón **Reiniciar** o tecla `R` |

## Peligros durante la emergencia
- **Humo desde el techo** (`Assets/Scripts/Emergencia/CapaHumo.cs`): en cada piso se forma una capa bajo el techo que va bajando; los pisos de arriba se llenan antes. Con la cabeza dentro no se puede correr, se camina más lento y se pierde vida (`DanoHumo.cs`). Agachado (`C`) la cabeza queda por debajo un buen rato.
- **Poca vida** (`EstadoJugador.cs`): menos velocidad, sin correr con menos de la mitad de vida, y la vista se oscurece y se nubla.
- **Derrumbes** (`DerrumbeEstructural.cs`): caen pedazos del techo y se hunden baldosas del piso (`LosaFragil_*`, creadas en `ConstructorFICCT.cs`) en los pisos 1 a 4 (solo al fondo de los ambientes). Un golpe de techo o caer a un piso inferior quita la mitad de la vida máxima. Los escombros y huecos llevan `NavMeshObstacle` con carving y las personas recalculan su ruta. Escaleras, pasillos, salidas y exterior no se derrumban.

## Misiones del simulacro

1. **Activar el pulsador de alarma (`E`)**: dispara la sirena, la evacuación general y las luces de emergencia.
2. **Cerrar una puerta cortafuego (`E`)**: frena el avance del humo y reduce el daño por inhalación dentro del edificio.
3. **Rescatar/guiar al menos 3 personas necesitadas (`E`)**: hay 4 personas con chaleco naranja y marcador superior (1 desorientada en Piso 1 y 3 atrapadas/heridas en Pisos 2, 3 y 4) que siguen al jugador hasta el Punto de Encuentro.
4. **Evacuar con vida al Punto de Encuentro (explanada al sur, junto al parqueo)**: al llegar con las misiones cumplidas finaliza con éxito automáticamente.

## Mapa requisito -> archivo

| Requisito | Implementación |
| --- | --- |
| 1. Edificio FICCT según los planos reales (planta baja abierta + 4 pisos, aulas, LAB REDES, CPD, auditorio, escalera interior + escalera exterior de emergencia, exterior con parqueo, asientos y punto de encuentro) | `Assets/Editor/ConstructorFICCT_Mapa.cs`, `Assets/Editor/ConstructorFICCT.cs`, `Assets/Scripts/LimiteEscenario.cs`, `Assets/Scripts/Emergencia/ZonaSegura.cs` |
| 2. >= 20 personas con NavMesh, actividad previa a la alarma, evacuación variada y persona desorientada | `Assets/Scripts/Emergencia/PersonaEvacuando.cs`, `Assets/Scripts/Emergencia/ActividadPersona.cs`, `Assets/Scripts/Emergencia/PersonaRescatable.cs`, `Assets/Editor/ConstructorFICCT.cs` |
| 3. >= 3 atrapados/heridos guiados con `E`, pulsador de alarma, puerta cortafuego, HUD y pantalla de resultados | `Assets/Scripts/Emergencia/IInteractuable.cs`, `Assets/Scripts/Emergencia/InteraccionJugador.cs`, `Assets/Scripts/Emergencia/PersonaRescatable.cs`, `Assets/Scripts/Emergencia/PulsadorAlarma.cs`, `Assets/Scripts/Emergencia/PuertaCortafuego.cs`, `Assets/Scripts/Emergencia/PuntoEncuentroInteractuable.cs`, `Assets/Scripts/Emergencia/GestorSimulacro.cs`, `Assets/Scripts/Emergencia/HudSimulacro.cs`, `Assets/Scripts/Emergencia/PantallaResultados.cs` |
| 4. Extintor recogible con raycast + partículas (apaga fuegos pequeños, no los grandes) | `Assets/Scripts/Emergencia/ExtintorRecogible.cs`, `Assets/Scripts/Emergencia/ExtintorJugador.cs`, `Assets/Scripts/Emergencia/Fuego.cs` |
| 5. Propagación de fuego + daño por humo más rápido de pie que agachado | `Assets/Scripts/Emergencia/PropagacionFuego.cs`, `Assets/Scripts/Emergencia/Fuego.cs`, `Assets/Scripts/Emergencia/HumoAmbiente.cs`, `Assets/Scripts/Emergencia/DanoHumo.cs`, `Assets/Scripts/ControladorPrimeraPersona.cs`, `Assets/Scripts/Emergencia/SaludJugador.cs` |
| 6. Ruta bloqueada con `NavMeshObstacle` (carving) y recálculo de agentes manteniendo libre la Salida de Emergencia | `Assets/Scripts/Emergencia/RutaBloqueada.cs`, `Assets/Scripts/Emergencia/PersonaEvacuando.cs`, `Assets/Editor/ConstructorFICCT.cs` |
| 7. Señales de salida en Shader Graph (normal/emergencia/bloqueada) y corte de luces normales con luces de emergencia | `Assets/Shaders/SenalSalida.shadergraph`, `Assets/Scripts/Emergencia/SenalSalida.cs`, `Assets/Scripts/Emergencia/LucesAlarma.cs`, `Assets/Scripts/Emergencia/GestorEmergencia.cs` |
| Extra: Build Windows x64 (`Build/Simulacro.exe`) e ignorado en Git | `Assets/Editor/BuildJuego.cs`, `.gitignore` |

## Mapa (según los planos de la FICCT)
- **Planta baja**: galería abierta con columnas. Recintos: Sala de Docentes, Caja, CI Sistemas, Bibliotecaria, Biblioteca, CI Industrial, CI Informática, CI Redes y Ventas.
- **Pisos 1 a 4**: pasillo central con aulas a ambos lados, zona de descanso, baños, oficinas y ascensor (no se usa en incendio). Piso 1: balcón, oficina y CPD. Piso 2: direcciones de carrera y sala de reuniones. Piso 3: decanatura y LAB REDES. Piso 4: auditorio.
- **Escaleras**: la interior (la real, en "U": subís un tramo, descanso, doblás a la derecha y subís otro), una escalera en el pasillo oeste que une solo el piso 2 con el piso 3, y una exterior de emergencia en el extremo este. Esta última **no está en el edificio real**: se agregó porque el enunciado pide dos salidas. Durante la emergencia un derrumbe bloquea el pie de la escalera interior.
- **Exterior**: vereda, asientos frente a la Sala de Docentes, parqueo con autos, camino de ingreso al oeste con portón, muro perimetral, árboles y punto de encuentro.
- **Misión de la puerta cortafuego**: puertas del CPD (piso 1) y del LAB REDES (piso 3).
- **Baños** con cubículos, inodoros y lavamanos. **Asientos** en la galería de planta baja y en las zonas de descanso.
- El **balcón** del piso 1 y la escalera exterior están al aire libre: ahí el humo no daña ni nubla la vista.
- Los carteles de los ambientes no se ven a través de las paredes (`Assets/Resources/TextoConProfundidad.shader` + `Assets/Scripts/TextoOcluido.cs`).

## Puntaje de rescates
Cada persona guiada al punto de encuentro suma puntos: **estudiante 5**, **docente 10**, **decano 30**. Hay 6 personas para rescatar: una estudiante desorientada (piso 1), un docente herido (oficina, piso 1), un estudiante atrapado (aula, piso 2), el **decano** (oficina del decano, piso 3), un docente atrapado (auditorio, piso 4) y una estudiante atrapada (baño, piso 4). El puntaje se ve en el panel de misiones y en la pantalla de resultados.

## Recorrido automático (video de presentación)

`Build/Simulacro.exe -recorrido` juega el simulacro solo: visita un aula, activa el pulsador, recoge el extintor,
rescata al estudiante del baño, al docente del auditorio y al decano, cierra la puerta cortafuego del LAB REDES,
apaga fuegos chicos, baja por la escalera de emergencia y llega al punto de encuentro.
Con `-grabar <carpeta>` guarda cada cuadro (30 fps) para armar el video. Lo hace `Assets/Scripts/RecorridoAutomatico.cs`;
sin esos argumentos el juego funciona normal.

## Autor

Fernando Torrez Acuña - 223044512

## 🎬 Video del recorrido

**[▶ Ver el video del recorrido (2:11)](Video/Video_Recorrido_Simulacro_FICCT.mp4)**

Recorrido completo del simulacro: alarma, extintor, rescate del estudiante, el docente y el decano, puerta cortafuego, evacuación por la escalera de emergencia y pantalla de resultados.
