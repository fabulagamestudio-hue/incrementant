using System;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Gancho de efeito visual da colônia, irmão de <see cref="Sfx"/>. A simulação só avisa o que aconteceu e onde
    /// (célula da grade e material, para a cor); quem escuta (<c>AntFarmGame</c>, fora do menu) decide o visual.
    /// Sem ouvintes (testes, fundo do menu) não custa nada.
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Algo visível aconteceu na célula dada. <c>CellMaterial.Empty</c> = sem cor própria. Inscreva e remova de forma simétrica.</summary>
        public event Action<FxId, Vector2Int, CellMaterial> Fx;

        void EmitFx(FxId id, int x, int y, CellMaterial material = CellMaterial.Empty) =>
            Fx?.Invoke(id, new Vector2Int(x, y), material);

        /// <summary>
        /// Um golpe tirou vida de alguém (pedido do desenvolvedor em 2026-10-26: números de dano): quanto, onde, se foi numa
        /// formiga (ou na rainha) ou num cupim (ou pulgão preto) e se matou. Fato para os números flutuantes; não muda o combate.
        /// Inscreva e remova de forma simétrica.
        /// </summary>
        public event Action<DamageHit> Damaged;

        void EmitDamage(int x, int y, float amount, bool toAnt, bool killed)
        {
            if (amount > 0f)
                Damaged?.Invoke(new DamageHit(new Vector2Int(x, y), amount, toAnt, killed));
        }

        /// <summary>Nutrientes saíram do estoque (compra na árvore, ovo posto): quanto foi gasto. Inscreva e remova de forma simétrica.</summary>
        public event Action<int> NutrientsSpent;

        void EmitSpent(int amount)
        {
            if (amount > 0)
                NutrientsSpent?.Invoke(amount);
        }
    }

    /// <summary>Golpe de combate visto de fora (<see cref="AntColony.Damaged"/>): só para o feedback.</summary>
    public readonly struct DamageHit
    {
        public readonly Vector2Int Cell;
        public readonly float Amount;
        /// <summary>A vítima é uma formiga ou a rainha (senão, um cupim ou um pulgão preto).</summary>
        public readonly bool ToAnt;
        /// <summary>O golpe matou (só nos cupins: a morte das formigas sai na contagem do fim do passo).</summary>
        public readonly bool Killed;

        public DamageHit(Vector2Int cell, float amount, bool toAnt, bool killed)
        {
            Cell = cell;
            Amount = amount;
            ToAnt = toAnt;
            Killed = killed;
        }
    }
}
