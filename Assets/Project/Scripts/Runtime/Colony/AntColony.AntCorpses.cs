using System;
using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Corpos das formigas mortas em combate (REQ-141, pedido do desenvolvedor em 2026-12-07). A formiga que morre deixa o
    /// corpo no chão (<see cref="AntCorpse"/>); as ociosas que retiram corpos de cupim (<see cref="AntRoles.ClearsCorpses"/>)
    /// o pegam pelo mesmo campo do combate e o levam à rainha (<see cref="AntState.CarryingAntCorpse"/>). Deixado junto dela,
    /// ela o come em <see cref="RaidSettings.AntCorpseEatSeconds"/> e recupera <see cref="RaidSettings.AntCorpseNutrientShare"/>
    /// do custo da cria daquele papel. Com hospital (REQ-142, <c>AntColony.Hospital.cs</c>), o corpo vai para uma cama em vez da
    /// rainha e volta vivo.
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Distância (xadrez) da rainha em que a formiga larga o corpo para ela comer.</summary>
        const int AntCorpseQueenReach = 2;
        /// <summary>
        /// Distância (xadrez) até onde a rainha continua comendo o corpo largado. Folgada porque ela anda pela sala (e, sem sala,
        /// pela câmara): com 3 células, ela se afastava, o corpo voltava a esperar e a mordida recomeçava (Play Mode, 2026-12-07).
        /// </summary>
        const int AntCorpseEatReach = 6;

        readonly List<AntCorpse> _antCorpses = new List<AntCorpse>();

        /// <summary>Corpos de formiga no chão, na boca de uma formiga ou sendo comidos pela rainha.</summary>
        public IReadOnlyList<AntCorpse> AntCorpses => _antCorpses;

        /// <summary>Corpos de formiga que a rainha já comeu desde o começo do mapa (não vai para o save).</summary>
        public int AntCorpsesEaten { get; private set; }

        /// <summary>Nutrientes que a rainha recuperou comendo corpos de formiga (não vai para o save).</summary>
        public int NutrientsFromAntCorpses { get; private set; }

        /// <summary>A rainha comeu um corpo de formiga: quantos nutrientes voltaram e onde ela está. Inscreva e remova de forma simétrica.</summary>
        public event Action<int, Vector2Int> AntCorpseEaten;

        /// <summary>
        /// A formiga morreu em combate: sai da colônia e deixa o corpo onde estava. O corpo vale a fração do custo de uma cria
        /// do mesmo papel agora (o custo cresce com as adultas, então é o que uma formiga dessas custa com a colônia deste
        /// tamanho; o custo pago no nascimento não fica guardado na formiga).
        /// </summary>
        void KillAnt(int index)
        {
            Ant ant = _ants[index];
            int value = Mathf.Max(0, Mathf.RoundToInt(CostOf(ant.Role) * RaidSettings.AntCorpseNutrientShare));
            RemoveAnt(index);
            var corpse = new AntCorpse { Value = value };
            corpse.Body.Role = ant.Role;
            corpse.Body.X = ant.X;
            corpse.Body.Y = ant.Y;
            corpse.Body.FacingX = ant.FacingX >= 0 ? 1 : -1;
            SnapVisual(corpse.Body);
            _antCorpses.Add(corpse);
            _raidDirty = true;
        }

        /// <summary>
        /// No chão, sem ninguém levando e com caminho até a rainha ou o hospital: alvo de quem retira corpos. O que está na cama
        /// não sai. O que espera no chão do hospital não é alvo do campo do combate: vai para a cama que vagar pela passagem do
        /// hospital (<see cref="TryStartBedTransfer"/>). Antes (KI-099), cada cama que vagava punha todos os corpos do chão nas
        /// origens do campo, e a fila de quem retira corpos dava meia-volta a cada cama ocupada ou vaga.
        /// </summary>
        bool AntCorpseAvailable(AntCorpse c) =>
            c.Carrier == null && !c.Eating && c.Bed == null && !WaitsInHospital(c) &&
            (_homeField.Get(c.X, c.Y) != FlowField.Unreachable || ReachesHospital(c.X, c.Y));

        /// <summary>Soma os corpos de formiga às origens do campo do combate e às partes a tirar (sem cupim no chão).</summary>
        void CollectAntCorpseSources()
        {
            foreach (AntCorpse c in _antCorpses)
            {
                if (!AntCorpseAvailable(c))
                    continue;
                _corpsePieces++;
                AddRaidSource(c.X, c.Y);
                AddRaidStand(c.X, c.Y);
            }
        }

        /// <summary>Corpo de formiga disponível encostado na célula (os corpos são poucos: varredura simples).</summary>
        AntCorpse AntCorpseNear(int x, int y)
        {
            foreach (AntCorpse c in _antCorpses)
            {
                if (Mathf.Abs(c.X - x) <= 1 && Mathf.Abs(c.Y - y) <= 1 && AntCorpseAvailable(c))
                    return c;
            }
            return null;
        }

        /// <summary>Terminou a mordida ao lado do corpo: pega-o na boca e sai rumo à rainha.</summary>
        bool TryTakeAntCorpse(AntCorpse corpse, Ant ant)
        {
            if (!AntCorpseAvailable(corpse) || _homeField.Get(ant.X, ant.Y) == FlowField.Unreachable && !ReachesHospital(ant.X, ant.Y))
                return false;
            corpse.Carrier = ant;
            ant.TargetX = ant.TargetY = -1; // a cama é escolhida no caminho (CarryAntCorpseToHospital)
            ant.CarriedAntCorpse = corpse;
            ant.State = AntState.CarryingAntCorpse;
            _raidDirty = true;
            return true;
        }

        bool NearQueen(int x, int y, int reach) => Mathf.Abs(x - Queen.X) <= reach && Mathf.Abs(y - Queen.Y) <= reach;

        /// <summary>
        /// Leva o corpo a uma cama do hospital (REQ-142) ou, sem hospital, pelo campo de casa até a rainha e o larga junto dela.
        /// Sem caminho, larga o corpo onde está.
        /// </summary>
        void UpdateCarryingAntCorpse(Ant ant)
        {
            AntCorpse corpse = ant.CarriedAntCorpse;
            if (corpse == null || !ReferenceEquals(corpse.Carrier, ant))
            {
                ant.CarriedAntCorpse = null;
                ant.State = AntState.Idle;
                return;
            }
            if (CarryAntCorpseToHospital(ant, corpse))
                return;
            ant.TargetX = ant.TargetY = -1;
            if (NearQueen(ant.X, ant.Y, AntCorpseQueenReach) && !QueenAway)
            {
                ant.CarriedAntCorpse = null;
                ant.State = AntState.Idle;
                ant.Cooldown = _settings.DropSeconds;
                corpse.Carrier = null;
                corpse.Body.X = ant.X;
                corpse.Body.Y = ant.Y;
                SnapVisual(corpse.Body);
                corpse.Eating = true;
                // Devolvido à rainha depois de ela se afastar, o corpo continua de onde ela parou de comer.
                if (corpse.EatTimer <= 0f)
                    corpse.EatTimer = RaidSettings.AntCorpseEatSeconds;
                Emit(SfxId.Drop, ant.X, ant.Y);
                _raidDirty = true;
                return;
            }
            if (_homeField.Get(ant.X, ant.Y) == FlowField.Unreachable)
            {
                DropAntCorpse(ant);
                Hold(ant);
                return;
            }
            WalkHomeTowards(ant, Queen.X, Queen.Y);
        }

        /// <summary>Larga o corpo de formiga onde ela está (luta, morte, sem caminho); ele volta a ser um corpo no chão.</summary>
        void DropAntCorpse(Ant ant)
        {
            AntCorpse corpse = ant.CarriedAntCorpse;
            if (corpse == null)
                return;
            ant.CarriedAntCorpse = null;
            if (ant.State == AntState.CarryingAntCorpse)
                ant.State = AntState.Idle;
            if (!ReferenceEquals(corpse.Carrier, ant))
                return;
            corpse.Carrier = null;
            corpse.Body.X = ant.X;
            corpse.Body.Y = ant.Y;
            SnapVisual(corpse.Body);
            _raidDirty = true;
        }

        /// <summary>
        /// Depois das formigas: o corpo na boca segue quem o leva; no chão, cai até um ponto de apoio; junto da rainha, ela o
        /// come e o saldo recebe o valor dele. Se a rainha saiu de perto, o corpo volta a esperar quem o leve.
        /// </summary>
        void TickAntCorpses(float deltaTime)
        {
            for (int i = _antCorpses.Count - 1; i >= 0; i--)
            {
                AntCorpse c = _antCorpses[i];
                Ant carrier = c.Carrier;
                if (carrier != null)
                {
                    if (carrier.State != AntState.CarryingAntCorpse || !ReferenceEquals(carrier.CarriedAntCorpse, c))
                    {
                        if (ReferenceEquals(carrier.CarriedAntCorpse, c))
                            carrier.CarriedAntCorpse = null;
                        c.Carrier = null;
                        _raidDirty = true;
                    }
                    else if (c.Body.X != carrier.X || c.Body.Y != carrier.Y)
                    {
                        c.Body.X = carrier.X;
                        c.Body.Y = carrier.Y;
                        SnapVisual(c.Body);
                    }
                    continue;
                }
                if (c.Bed != null)
                    continue; // deitado na cama: TickBeds cuida dele
                SettleBody(c.Body);
                if (!c.Eating)
                    continue;
                if (QueenAway || QueenDown || !NearQueen(c.X, c.Y, AntCorpseEatReach))
                {
                    c.Eating = false;
                    _raidDirty = true;
                    continue;
                }
                c.EatTimer -= deltaTime;
                if (c.EatTimer > 0f)
                    continue;
                Nutrients += c.Value;
                NutrientsFromAntCorpses += c.Value;
                AntCorpsesEaten++;
                Emit(SfxId.Munch, Queen.X, Queen.Y);
                if (c.Value > 0)
                    AntCorpseEaten?.Invoke(c.Value, new Vector2Int(Queen.X, Queen.Y));
                _antCorpses.RemoveAt(i);
                _raidDirty = true;
            }
        }

        // ---------------------------------------------------------------- save

        /// <summary>Corpos de formiga para o save (o que estava na boca de uma formiga vai como corpo no chão, onde ela estava).</summary>
        public void ExportAntCorpses(List<AntCorpseRecord> result)
        {
            result.Clear();
            foreach (AntCorpse c in _antCorpses)
            {
                result.Add(new AntCorpseRecord
                {
                    X = c.X, Y = c.Y, FacingX = c.Body.FacingX, Role = (byte)c.Role, Value = c.Value,
                    Eating = c.Eating && c.Carrier == null, EatTimer = c.EatTimer,
                    InBed = c.Bed != null, Doses = c.Doses, Treated = c.Treated,
                });
            }
        }

        /// <summary>
        /// Põe de volta os corpos de formiga de um save (antes da versão 47, nenhum). Chame depois de <see cref="RestoreBeds"/>:
        /// o corpo que estava na cama volta a ela (versão 48).
        /// </summary>
        public void RestoreAntCorpses(IReadOnlyList<AntCorpseRecord> corpses)
        {
            foreach (Ant ant in _ants)
                ant.CarriedAntCorpse = null;
            foreach (Bed b in _beds)
                b.Patient = null;
            _antCorpses.Clear();
            if (corpses != null)
            {
                foreach (AntCorpseRecord r in corpses)
                {
                    if (!_grid.InBounds(r.X, r.Y) || !Enum.IsDefined(typeof(AntRole), (AntRole)r.Role))
                        continue;
                    var c = new AntCorpse
                    {
                        Value = Mathf.Max(0, r.Value), Eating = r.Eating, EatTimer = r.EatTimer, Doses = r.Doses,
                        Treated = Mathf.Max(0f, r.Treated),
                    };
                    c.Body.Role = (AntRole)r.Role;
                    c.Body.X = r.X;
                    c.Body.Y = r.Y;
                    c.Body.FacingX = r.FacingX >= 0 ? 1 : -1;
                    SnapVisual(c.Body);
                    if (r.InBed && BedForRestoredCorpse(r.X, r.Y) is Bed bed)
                    {
                        c.Bed = bed;
                        bed.Patient = c;
                    }
                    _antCorpses.Add(c);
                }
            }
            _raidDirty = true;
        }
    }
}
