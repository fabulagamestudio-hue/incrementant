using System;
using System.Threading.Tasks;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.Texts;
using UnityEngine;

namespace Fabula.Incrementant.AntFarm
{
    /// <summary>
    /// Auto-save (KI-005): grava em <see cref="SaveStorage.AutoSavePath"/>, separado do save rápido, guardando o anterior em
    /// <c>.bak</c>. Gatilhos: tempo de jogo rodando (sem pausa), marcos (compra de evolução, ataque de cupins sobrevivido) e
    /// saída (voltar ao menu principal, fechar o jogo). A captura é no frame; a gravação do arquivo vai para segundo plano,
    /// menos na saída, que grava na hora. Ver <c>AntFarmGuide.md</c>, seção Save.
    /// </summary>
    public sealed partial class AntFarmGame
    {
        [Header("Auto-save")]
        [Tooltip("Segundos de jogo rodando (tempo real, sem contar a pausa) entre dois auto-saves.")]
        [SerializeField, Min(30f)] float _autoSaveInterval = 300f;
        [Tooltip("Segundos reais mínimos entre o último auto-save e o de um marco (compra de evolução, ataque de cupins sobrevivido).")]
        [SerializeField, Min(0f)] float _autoSaveMilestoneGap = 60f;

        float _autoSaveRunning;
        float _lastAutoSaveAt;
        bool _autoSaveMilestone;
        int _seenPurchases;
        int _seenRaidsSurvived;
        Task _autoSaveWrite;
        double _autoSaveWriteSeconds;

        GameSnapshot CaptureSnapshot()
        {
            GameSnapshot snapshot = GameSnapshot.Capture(_grid, _colony, _rain, _water, (int)_mapSource, _seed, _matchTimer.Seconds, _vegetation);
            snapshot.Difficulty = (byte)Difficulty;
            return snapshot;
        }

        /// <summary>Recomeça a contagem: chamado ao gerar ou carregar uma colônia.</summary>
        void ResetAutoSave()
        {
            _autoSaveRunning = 0f;
            _lastAutoSaveAt = Time.unscaledTime;
            _autoSaveMilestone = false;
            _seenPurchases = _colony != null ? _colony.Purchases : 0;
            _seenRaidsSurvived = _colony != null ? _colony.RaidsSurvived : 0;
        }

        void UpdateAutoSave()
        {
            if (_showcase || _colony == null)
                return;
            PollAutoSaveWrite();
            if (_colony.GameOver)
                return;
            if (!_paused)
                _autoSaveRunning += Time.unscaledDeltaTime;
            if (_colony.Purchases != _seenPurchases || _colony.RaidsSurvived != _seenRaidsSurvived)
            {
                _seenPurchases = _colony.Purchases;
                _seenRaidsSurvived = _colony.RaidsSurvived;
                _autoSaveMilestone = true;
            }
            bool byTime = _autoSaveRunning >= _autoSaveInterval;
            bool byMilestone = _autoSaveMilestone && Time.unscaledTime - _lastAutoSaveAt >= _autoSaveMilestoneGap;
            if (byTime || byMilestone)
                AutoSave(false);
        }

        /// <summary>
        /// Auto-save na saída da partida (voltar ao menu principal, fechar o jogo): grava na hora. Não grava a vitrine do menu
        /// nem a colônia que já acabou.
        /// </summary>
        public void SaveOnExit()
        {
            if (_showcase || _colony == null || _colony.GameOver)
                return;
            AutoSave(true);
        }

        void OnApplicationQuit() => SaveOnExit();

        void AutoSave(bool now)
        {
            if (_autoSaveWrite != null && !_autoSaveWrite.IsCompleted)
            {
                if (!now)
                    return; // a gravação anterior ainda não terminou; tenta de novo no próximo frame
                WaitAutoSaveWrite();
            }
            _autoSaveRunning = 0f;
            _lastAutoSaveAt = Time.unscaledTime;
            _autoSaveMilestone = false;
            string path = SaveStorage.AutoSavePath; // persistentDataPath só pode ser lido na thread principal
            GameSnapshot snapshot;
            try
            {
                snapshot = CaptureSnapshot();
            }
            catch (Exception e)
            {
                ReportAutoSaveFailure(path, e);
                return;
            }
            _autoSaveWriteSeconds = snapshot.MatchSeconds;
            if (now)
            {
                try
                {
                    SaveStorage.Write(path, snapshot, true);
                }
                catch (Exception e)
                {
                    ReportAutoSaveFailure(path, e);
                }
                return;
            }
            _autoSaveWrite = Task.Run(() => SaveStorage.Write(path, snapshot, true));
        }

        void WaitAutoSaveWrite()
        {
            try
            {
                _autoSaveWrite.Wait();
            }
            catch (AggregateException)
            {
                // a falha é relatada por PollAutoSaveWrite
            }
            PollAutoSaveWrite();
        }

        void PollAutoSaveWrite()
        {
            if (_autoSaveWrite == null || !_autoSaveWrite.IsCompleted)
                return;
            Task done = _autoSaveWrite;
            _autoSaveWrite = null;
            if (done.IsFaulted)
                ReportAutoSaveFailure(SaveStorage.AutoSavePath, done.Exception?.InnerException ?? done.Exception);
            else
                ShowSaveStatus(Loc.T("save.autosaved", MatchTimer.Format(_autoSaveWriteSeconds)));
        }

        void ReportAutoSaveFailure(string path, Exception e)
        {
            Debug.LogError($"{name}: falha no auto-save em '{path}': {e}", this);
            ShowSaveStatus(Loc.T("save.failsave", e?.Message));
        }
    }
}
