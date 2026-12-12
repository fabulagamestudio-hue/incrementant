using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Fabula.Incrementant.Save
{
    /// <summary>
    /// Lê e grava os saves em <c>Application.persistentDataPath/Saves</c>: o save rápido (F5 e menu de pausa) e o auto-save,
    /// que guarda a versão anterior em <c>.bak</c>. O Continuar do menu principal lê o mais recente (<see cref="ContinueCandidates"/>).
    /// </summary>
    public static class SaveStorage
    {
        public const string QuickSaveName = "quicksave.sav";
        public const string AutoSaveName = "autosave.sav";
        public const string BackupSuffix = ".bak";

        public static string DirectoryPath => Path.Combine(Application.persistentDataPath, "Saves");

        public static string QuickSavePath => Path.Combine(DirectoryPath, QuickSaveName);

        public static string AutoSavePath => Path.Combine(DirectoryPath, AutoSaveName);

        /// <summary>
        /// Grava num arquivo temporário e troca no fim, para uma falha no meio não destruir o save anterior. Com
        /// <paramref name="keepBackup"/>, o arquivo anterior vira <c>path.bak</c> em vez de ser apagado. Não usa API da Unity:
        /// pode rodar fora da thread principal (o auto-save grava em segundo plano).
        /// </summary>
        public static void Write(string path, GameSnapshot snapshot, bool keepBackup = false)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            using (FileStream stream = File.Create(temp))
                snapshot.Write(stream);
            if (File.Exists(path))
            {
                if (keepBackup)
                {
                    string backup = path + BackupSuffix;
                    if (File.Exists(backup))
                        File.Delete(backup);
                    File.Move(path, backup);
                }
                else
                    File.Delete(path);
            }
            File.Move(temp, path);
        }

        public static GameSnapshot Read(string path)
        {
            using (FileStream stream = File.OpenRead(path))
                return GameSnapshot.Read(stream);
        }

        /// <summary>
        /// Saves que o Continuar pode abrir (save rápido, auto-save e a cópia anterior do auto-save), do mais recente para o
        /// mais antigo. Quem lê tenta na ordem e pula o que não servir.
        /// </summary>
        public static List<string> ContinueCandidates()
        {
            var found = new List<string>();
            foreach (string path in new[] { QuickSavePath, AutoSavePath, AutoSavePath + BackupSuffix })
                if (File.Exists(path))
                    found.Add(path);
            found.Sort((a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
            return found;
        }

        public static bool AnySave() => File.Exists(QuickSavePath) || File.Exists(AutoSavePath) || File.Exists(AutoSavePath + BackupSuffix);
    }
}
