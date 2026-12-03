using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Corpos de cupim (pedido do desenvolvedor em 2026-10-26). Vão para o save (<see cref="CorpseRecord"/>). Com uma área de
    /// resíduos de restos (em folhas ou em água) com lugar para o corpo inteiro, a formiga que vai desmembrar um corpo ainda
    /// inteiro o leva todo para lá (<see cref="AntState.CarryingCorpse"/>): ele fica deitado ocupando as células do desenho
    /// (<see cref="RaidSettings.WholeCorpseSize"/>) e, depois do tempo de decomposição, vira
    /// <see cref="RaidSettings.WholeCorpseLeaves"/> folhas na área (4× o que renderia desmembrado). Sem área ou sem lugar, as
    /// formigas desmembram como antes.
    /// </summary>
    public sealed partial class AntColony
    {
        // Células ocupadas pelos corpos inteiros deitados nas áreas de resíduos: nenhum item entra nelas.
        readonly HashSet<int> _corpseCells = new HashSet<int>();
        // Pontos (célula do meio da base) onde cabe um corpo inteiro, nas áreas de restos e de folhas; campo até eles.
        readonly List<int> _corpseSiteSources = new List<int>();
        FlowField _corpseSiteField;
        bool _corpseSiteIdle = true;
        int _corpseSites;
        // Formigas levando um corpo inteiro (recontadas a cada Tick e somadas na hora em que uma pega o corpo).
        int _corpseCarriers;

        /// <summary>Corpos inteiros que as formigas deitaram numa área de resíduos desde o começo do mapa (não vai para o save).</summary>
        public int WholeCorpsesPlaced { get; private set; }

        /// <summary>Corpos inteiros que já viraram folhas na área de resíduos (não vai para o save).</summary>
        public int WholeCorpsesRotted { get; private set; }

        /// <summary>Lugares livres para um corpo inteiro nas áreas de resíduos (contados só com corpo inteiro no mapa).</summary>
        public int CorpseSites => _corpseSites;

        /// <summary>Há lugar para mais um corpo inteiro (descontando os que já estão a caminho) e a sala de resíduos trabalha.</summary>
        bool WholeCorpseOpen =>
            RaidSettings.WholeCorpseYield > 0 && _corpseSites > _corpseCarriers && Work.IsEnabled(WorkSection.WasteRoom);

        /// <summary>Corpo de cupim (não de pulgão preto) sem nenhuma parte tirada.</summary>
        static bool IsWholeCorpse(Termite t) => !t.Aphid && t.Pieces > 0 && t.LeavesLeft + t.RemainsLeft == t.Pieces;

        bool UnderCorpse(int x, int y) => _corpseCells.Count > 0 && _corpseCells.Contains(_grid.ToIndex(x, y));

        /// <summary>Algum corpo inteiro no chão ou na boca de uma formiga: só então os lugares da área são procurados.</summary>
        bool WholeCorpseWanted()
        {
            if (RaidSettings.WholeCorpseYield <= 0)
                return false;
            foreach (Termite t in _termites)
            {
                if (!t.Alive && !t.Placed && (t.Carrier != null || IsWholeCorpse(t)))
                    return true;
            }
            return false;
        }

        /// <summary>O corpo deitado ocupa <c>width</c> × <c>height</c> células, da célula da base para cima, centrado nela.</summary>
        void CorpseSiteSize(out int left, out int width, out int height)
        {
            Vector2Int size = RaidSettings.WholeCorpseSize;
            width = size.x;
            height = size.y;
            left = (width - 1) / 2;
        }

        /// <summary>
        /// Cabe um corpo inteiro com a base na célula: ela caminhável e todas as células do corpo livres (como as vagas das
        /// folhas: sem material, item, água nem nutriente) na área de resíduos do mesmo modo.
        /// </summary>
        bool IsCorpseSite(int x, int y)
        {
            if (!_walkability.IsWalkable(x, y))
                return false;
            byte kind = _grid.GetWasteKind(x, y);
            CorpseSiteSize(out int left, out int width, out int height);
            for (int dy = 0; dy < height; dy++)
            for (int dx = -left; dx < width - left; dx++)
            {
                int cx = x + dx, cy = y + dy;
                if (!_grid.InBounds(cx, cy) || !IsLeafSpot(cx, cy) || _grid.GetWasteKind(cx, cy) != kind)
                    return false;
            }
            return true;
        }

        /// <summary>Campo até os lugares de corpo inteiro juntados por <see cref="BuildWasteField"/> (criado no primeiro uso).</summary>
        void BuildCorpseSiteField()
        {
            _corpseSites = _corpseSiteSources.Count;
            if (_corpseSites == 0)
            {
                if (!_corpseSiteIdle)
                {
                    _corpseSiteField.Invalidate();
                    _corpseSiteIdle = true;
                }
                return;
            }
            _corpseSiteIdle = false;
            _corpseSiteField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
            UpdateField(_corpseSiteField, _corpseSiteSources);
            _corpseSiteSources.Clear();
        }

        int CorpseSiteDistance(int x, int y) =>
            _corpseSites > 0 && !_corpseSiteIdle ? _corpseSiteField.Get(x, y) : FlowField.Unreachable;

        /// <summary>
        /// Terminou o trabalho no corpo: se ele está inteiro e há lugar e caminho até uma área de resíduos de restos, a formiga
        /// sai com o corpo todo em vez de uma parte.
        /// </summary>
        bool TryTakeWholeCorpse(Termite corpse, Ant ant)
        {
            if (!WholeCorpseOpen || !IsWholeCorpse(corpse) || corpse.Carrier != null || corpse.Placed ||
                !SectionAllows(WorkSection.WasteRoom, ant) || CorpseSiteDistance(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            corpse.Carrier = ant;
            ant.CarriedCorpse = corpse;
            ant.State = AntState.CarryingCorpse;
            _corpseCarriers++;
            _raidDirty = true;
            return true;
        }

        /// <summary>Desce o campo dos lugares de corpo inteiro e deita o corpo no primeiro que alcança. Sem lugar, larga o corpo ali.</summary>
        void UpdateCarryingCorpse(Ant ant)
        {
            Termite corpse = ant.CarriedCorpse;
            if (corpse == null || !ReferenceEquals(corpse.Carrier, ant))
            {
                ant.CarriedCorpse = null;
                ant.State = AntState.Idle;
                return;
            }
            int d = CorpseSiteDistance(ant.X, ant.Y);
            if (d == FlowField.Unreachable)
            {
                DropCorpse(ant); // a área encheu, sumiu ou ficou sem caminho: o corpo volta ao chão e é desmembrado
                return;
            }
            if (d == 0 && TryPlaceCorpse(ant, corpse))
                return;
            if (d > 0 && StepDownhill(ant, _corpseSiteField))
                return;
            // No lugar, mas ele deixou de servir (outro corpo, um item, água): o campo é refeito.
            _raidDirty = true;
            Hold(ant);
        }

        bool TryPlaceCorpse(Ant ant, Termite corpse)
        {
            int kind = _grid.GetWasteKind(ant.X, ant.Y);
            if (!_grid.IsWasteRoom(ant.X, ant.Y) || kind != RemainsMode && kind != LeavesMode || !IsCorpseSite(ant.X, ant.Y))
                return false;
            ant.CarriedCorpse = null;
            ant.State = AntState.Idle;
            ant.Cooldown = _settings.DropSeconds;
            corpse.Carrier = null;
            corpse.Placed = true;
            corpse.Body.X = ant.X;
            corpse.Body.Y = ant.Y;
            SnapVisual(corpse.Body);
            CorpseSiteSize(out int left, out int width, out int height);
            corpse.Site = new RectInt(ant.X - left, ant.Y, width, height);
            corpse.DecayTimer = RaidSettings.WasteDecaySeconds * Effects.WasteTime;
            corpse.PendingLeaves = RaidSettings.WholeCorpseLeaves;
            ReserveCorpseSite(corpse);
            WholeCorpsesPlaced++;
            WasteDeposited++;
            Emit(SfxId.Drop, ant.X, ant.Y);
            _grid.TouchStore(); // as vagas da área mudaram
            _raidDirty = true;
            return true;
        }

        /// <summary>Larga o corpo inteiro onde a formiga está (luta, morte, sem lugar); ele volta a ser um corpo comum no chão.</summary>
        void DropCorpse(Ant ant)
        {
            Termite corpse = ant.CarriedCorpse;
            if (corpse == null)
                return;
            ant.CarriedCorpse = null;
            if (ant.State == AntState.CarryingCorpse)
                ant.State = AntState.Idle;
            if (!ReferenceEquals(corpse.Carrier, ant))
                return;
            corpse.Carrier = null;
            corpse.Body.X = ant.X;
            corpse.Body.Y = ant.Y;
            SnapVisual(corpse.Body);
            _raidDirty = true;
        }

        /// <summary>O corpo na boca anda com a formiga; se ela largou o estado (seção parada, outro trabalho), o corpo fica no chão.</summary>
        void FollowCarrier(Termite t)
        {
            Ant carrier = t.Carrier;
            if (carrier.State != AntState.CarryingCorpse || !ReferenceEquals(carrier.CarriedCorpse, t))
            {
                if (ReferenceEquals(carrier.CarriedCorpse, t))
                    carrier.CarriedCorpse = null;
                t.Carrier = null;
                _raidDirty = true;
                return;
            }
            if (t.Body.X == carrier.X && t.Body.Y == carrier.Y)
                return;
            t.Body.X = carrier.X;
            t.Body.Y = carrier.Y;
            SnapVisual(t.Body);
        }

        /// <summary>
        /// Corpo inteiro deitado na área: espera a decomposição e vira folhas nas células dele e nas livres em volta, da mesma
        /// área. Sem lugar para todas, as que faltam saem conforme a área abre vaga. <c>true</c> = acabou (sai da lista).
        /// </summary>
        bool UpdatePlacedCorpse(Termite t, float deltaTime)
        {
            // A área foi apagada embaixo do corpo: ele volta a ser um corpo comum, que cai e é desmembrado.
            if (!_grid.IsWasteRoom(t.X, t.Y))
            {
                ReleaseCorpseSite(t);
                t.Placed = false;
                t.Site = default;
                t.PendingLeaves = 0;
                _grid.TouchStore();
                _raidDirty = true;
                return false;
            }
            t.DecayTimer -= deltaTime;
            if (t.DecayTimer > 0f)
                return false;
            if (t.Site.width > 0)
            {
                // O corpo some (o desenho para): as células dele recebem as primeiras folhas.
                ReleaseCorpseSite(t);
                t.Site = default;
                _grid.TouchStore();
            }
            EmitCorpseLeaves(t);
            if (t.PendingLeaves > 0)
            {
                t.DecayTimer = RemainsRetrySeconds;
                return false;
            }
            WholeCorpsesRotted++;
            return true;
        }

        void EmitCorpseLeaves(Termite t)
        {
            int x = t.X, y = t.Y;
            bool self = IsLeafSpot(x, y);
            FindLeafSpots(x, y, Mathf.Max(0, t.PendingLeaves - (self ? 1 : 0)));
            if (self && t.PendingLeaves > 0)
                _leafSpots.Add(_grid.ToIndex(x, y));
            int w = _grid.Width;
            byte leaf = StoredItems.Of(CellMaterial.PlantLeaf);
            foreach (int cell in _leafSpots)
            {
                if (t.PendingLeaves <= 0)
                    break;
                int lx = cell % w, ly = cell / w;
                // Tom variado e determinístico, como as folhas do resto de cupim.
                _grid.SetStored(lx, ly, leaf, (byte)(104 + (cell * 37 & 47)));
                if (IsConversionInput(lx, ly, leaf))
                    TrackWaste(lx, ly);
                t.PendingLeaves--;
            }
        }

        void ReserveCorpseSite(Termite t)
        {
            for (int y = t.Site.yMin; y < t.Site.yMax; y++)
            for (int x = t.Site.xMin; x < t.Site.xMax; x++)
            {
                if (_grid.InBounds(x, y))
                    _corpseCells.Add(_grid.ToIndex(x, y));
            }
        }

        void ReleaseCorpseSite(Termite t)
        {
            for (int y = t.Site.yMin; y < t.Site.yMax; y++)
            for (int x = t.Site.xMin; x < t.Site.xMax; x++)
            {
                if (_grid.InBounds(x, y))
                    _corpseCells.Remove(_grid.ToIndex(x, y));
            }
        }

        // ---------------------------------------------------------------- save

        /// <summary>Corpos para o save (o que estava na boca de uma formiga vai como corpo no chão, onde ela estava).</summary>
        public void ExportCorpses(List<CorpseRecord> result)
        {
            result.Clear();
            foreach (Termite t in _termites)
            {
                if (t.Alive || !t.Placed && t.LeavesLeft + t.RemainsLeft <= 0)
                    continue;
                result.Add(new CorpseRecord
                {
                    X = t.X, Y = t.Y, FacingX = t.Body.FacingX,
                    Leaves = t.LeavesLeft, Remains = t.RemainsLeft, Pieces = t.Pieces, Aphid = t.Aphid,
                    Placed = t.Placed, DecayTimer = t.DecayTimer, PendingLeaves = t.PendingLeaves,
                });
            }
        }

        /// <summary>Põe de volta os corpos de um save (depois de <see cref="RestoreRaids"/>, que esvazia a lista dos cupins).</summary>
        public void RestoreCorpses(IReadOnlyList<CorpseRecord> corpses)
        {
            for (int i = _termites.Count - 1; i >= 0; i--)
            {
                if (!_termites[i].Alive)
                    _termites.RemoveAt(i);
            }
            _corpseCells.Clear();
            if (corpses != null)
            {
                foreach (CorpseRecord r in corpses)
                {
                    if (!_grid.InBounds(r.X, r.Y))
                        continue;
                    Termite t = NewTermite(r.X, r.Y);
                    t.Phase = TermitePhase.Dead;
                    t.Health = 0f;
                    t.Body.FacingX = r.FacingX >= 0 ? 1 : -1;
                    t.Aphid = r.Aphid;
                    t.LeavesLeft = Mathf.Max(0, r.Leaves);
                    t.RemainsLeft = Mathf.Max(0, r.Remains);
                    t.Pieces = Mathf.Max(r.Pieces, t.LeavesLeft + t.RemainsLeft);
                    if (r.Placed)
                    {
                        t.Placed = true;
                        t.DecayTimer = r.DecayTimer;
                        t.PendingLeaves = Mathf.Max(0, r.PendingLeaves);
                        CorpseSiteSize(out int left, out int width, out int height);
                        t.Site = new RectInt(r.X - left, r.Y, width, height);
                        ReserveCorpseSite(t);
                    }
                    _termites.Add(t);
                }
            }
            _grid.TouchStore();
            _raidDirty = true;
        }
    }
}
