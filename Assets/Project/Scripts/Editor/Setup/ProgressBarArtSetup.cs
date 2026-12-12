using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.EditorTools.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Fabula.Incrementant.EditorTools.Setup
{
    /// <summary>
    /// Cria/preenche o asset <see cref="ProgressBarArt"/> com os sprites de <c>Sprites/progress/world</c> (REQ-201) e liga-o ao
    /// <see cref="AntFarmGame"/>. Chamado pelo <see cref="AntFarmSceneSetup.BuildWorld"/> e pelo menu, que só mexe nesse campo da
    /// cena AntFarm. Idempotente.
    /// </summary>
    public static class ProgressBarArtSetup
    {
        public const string AssetPath = "Assets/Project/Data/ProgressBarArt.asset";
        const string Folder = UiSpriteImporter.SpritesFolder + "/" + UiSpriteImporter.WorldBarsPrefix;

        [MenuItem("Incrementant/Arte/Ligar arte das barras de progresso")]
        static void AssignToScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            UiSpriteImporter.Apply();
            var scene = EditorSceneManager.OpenScene(AntFarmSceneSetup.ScenePath, OpenSceneMode.Single);
            AntFarmGame game = Object.FindFirstObjectByType<AntFarmGame>();
            if (game == null)
            {
                Debug.LogError("[ProgressBarArtSetup] AntFarmGame não encontrado: rode Incrementant/Setup/Criar cena AntFarm.");
                return;
            }
            Assign(game);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[ProgressBarArtSetup] Arte das barras de progresso ligada ao AntFarmGame.");
        }

        /// <summary>Garante o asset preenchido e o atribui ao campo <c>_progressBarArt</c> do jogo.</summary>
        public static void Assign(AntFarmGame game)
        {
            ProgressBarArt art = EnsureAsset();
            var serialized = new SerializedObject(game);
            serialized.FindProperty("_progressBarArt").objectReferenceValue = art;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static ProgressBarArt EnsureAsset()
        {
            var art = AssetDatabase.LoadAssetAtPath<ProgressBarArt>(AssetPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<ProgressBarArt>();
                AssetDatabase.CreateAsset(art, AssetPath);
            }
            var serialized = new SerializedObject(art);
            Set(serialized, "_track", "world_track");
            Set(serialized, "_fillGold", "world_fill_gold");
            Set(serialized, "_fillMagenta", "world_fill_magenta");
            Set(serialized, "_fillTeal", "world_fill_teal");
            Set(serialized, "_fillGray", "world_fill_gray");
            Set(serialized, "_sprout", "world_sprout");
            Set(serialized, "_healthTrack", "world_hp_track");
            Set(serialized, "_healthGreen", "world_hp_fill_green");
            Set(serialized, "_healthYellow", "world_hp_fill_yellow");
            Set(serialized, "_healthRed", "world_hp_fill_red");
            Set(serialized, "_dropFrame", "world_drop_frame");
            Set(serialized, "_dropFill", "world_drop_fill");
            Set(serialized, "_dropFillGray", "world_drop_fill_gray");
            if (serialized.ApplyModifiedPropertiesWithoutUndo())
                EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssetIfDirty(art);
            if (!art.IsComplete)
                Debug.LogWarning($"[ProgressBarArtSetup] Faltam sprites em {Folder}: rode Incrementant/UI/Aplicar importação e 9-slice dos sprites.", art);
            return art;
        }

        static void Set(SerializedObject serialized, string field, string file)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}{file}.png");
            SerializedProperty property = serialized.FindProperty(field);
            if (sprite != null && property.objectReferenceValue != sprite)
                property.objectReferenceValue = sprite;
        }
    }
}
