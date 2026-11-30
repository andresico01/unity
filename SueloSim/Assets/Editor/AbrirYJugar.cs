using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// Abre la escena Main y pulsa Play. Se usa al lanzar Unity con
/// -executeMethod AbrirYJugar.Main
/// </summary>
public static class AbrirYJugar
{
    [MenuItem("SueloSim/Abrir Main y pulsar Play")]
    public static void Main()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
    }
}
