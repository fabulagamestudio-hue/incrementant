using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// O dedo quebra bloco (pedido do desenvolvedor em 2026-12-03): o jogador faz o trabalho de uma formiga. Um clique num
    /// bloco escavável encostado no formigueiro o solta na hora e deixa no lugar o item do bloco (o mesmo que a formiga levaria
    /// na boca), que vira um item solto: as ociosas só o pegam e levam ao depósito de construção ou ao despejo
    /// (<see cref="TryStartLooseBlock"/>), antes de cavar outro e antes do depósito e da pilha de fora quando a obra ou um
    /// canteiro pede terra. O bloco rende com a mesma chance da formiga (<see cref="BreaksEmpty"/>). Serve para o começo, quando há poucas formigas; com a colônia grande o dedo deixa de
    /// fazer falta.
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>
        /// Dano de um clique do dedo em cupim (<see cref="HitTermiteAt"/>) ou no bicho-pau (<see cref="HitStickInsectAt"/>):
        /// <see cref="RaidSettings.FingerDamage"/> vezes a linha Dedo forte (DDN, <see cref="Upgrades.UpgradeEffects.FingerDamageFactor"/>).
        /// </summary>
        public float FingerDamage => RaidSettings.FingerDamage * Effects.FingerDamageFactor;

        /// <summary>Blocos que o dedo do jogador quebrou desde o começo do mapa (não vai para o save).</summary>
        public int FingerBrokenBlocks { get; private set; }

        /// <summary>
        /// Dedo em pincel (REQ-188): no Fácil e no Aprendiz o dedo quebra no círculo do pincel enquanto arrasta
        /// (<see cref="BrushBreakAt"/>), com o tamanho do pincel de marcação.
        /// </summary>
        public bool FingerBrush => Menu.GameDifficultyScales.FingerBrush(_difficulty);

        /// <summary>
        /// Dedo livre (REQ-188): só no Aprendiz o dedo quebra qualquer sólido menos a rocha-mãe, em qualquer lugar
        /// (<see cref="CanFingerBreak"/>). No Fácil o pincel segue as regras do Normal.
        /// </summary>
        public bool FreeFinger => Menu.GameDifficultyScales.FreeFinger(_difficulty);

        /// <summary>
        /// Quebra o bloco da célula com o dedo. <c>false</c> (nada muda) se a célula não é um bloco que o dedo quebra
        /// (<see cref="CanFingerBreak"/>).
        /// </summary>
        public bool BreakBlockAt(int x, int y)
        {
            if (GameOver || !CanFingerBreak(x, y))
                return false;
            CellMaterial item = BreakCell(x, y);
            Emit(SfxId.Dig, x, y);
            EmitFx(FxId.Dig, x, y, item);
            return true;
        }

        /// <summary>
        /// Pincel do dedo (<see cref="FingerBrush"/>): quebra todo bloco que o dedo quebra (<see cref="CanFingerBreak"/>) no
        /// círculo de raio <paramref name="radius"/> em volta da célula, com um som e um efeito só, no centro. Devolve quantos
        /// quebrou (0 fora do Fácil e do Aprendiz). No Fácil só sai o que encosta no formigueiro: arrastando, o túnel avança a
        /// cada rodada de campos, e o bloco recém-quebrado já abre o vizinho antes dela (<see cref="OpensToAnthill"/>).
        /// </summary>
        public int BrushBreakAt(int cx, int cy, int radius)
        {
            if (GameOver || !FingerBrush)
                return 0;
            int r2 = radius * radius, count = 0;
            CellMaterial last = CellMaterial.Empty;
            for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
            {
                if (dx * dx + dy * dy > r2 || !CanFingerBreak(cx + dx, cy + dy))
                    continue;
                last = BreakCell(cx + dx, cy + dy);
                count++;
            }
            if (count > 0)
            {
                Emit(SfxId.Dig, cx, cy);
                EmitFx(FxId.Dig, cx, cy, last);
            }
            return count;
        }

        /// <summary>
        /// Solta a célula e deixa no lugar o item do bloco (o mesmo que a formiga levaria na boca), que vira um item solto.
        /// Planta em pé só se solta, como a formiga faz ao colher: vira pixel caído, marcado para a colheita.
        /// </summary>
        CellMaterial BreakCell(int x, int y)
        {
            CellMaterial material = _grid.Get(x, y);
            byte shade = _grid.GetShade(x, y);
            FingerBrokenBlocks++;
            if (CellMaterials.IsPlant(material))
            {
                // Passa por Empty como em FinishDig: trocar planta por não-planta guardaria a planta atrás da célula.
                CellMaterial debris = CellMaterials.ToDebris(material);
                _grid.Set(x, y, CellMaterial.Empty, 0);
                _grid.Set(x, y, debris, shade);
                _grid.SetMarked(x, y, true);
                VegetationSimulation.DropDisconnected(_grid, x, y);
                return debris;
            }
            CellMaterial item = FingerItemOf(material);
            // Mesma chance de vir vazio que o bloco quebrado pela formiga, com as linhas de aproveitamento (BTE, BRO…).
            bool empty = BreaksEmpty(material);
            _grid.Set(x, y, CellMaterial.Empty, 0);
            _grid.NoteDug(x, y); // o primeiro buraco do tutorial, em qualquer grama, já é boca do formigueiro
            // Uma planta guardada atrás da terra volta ao lugar (PixelGrid.Set): aí o item não tem onde ficar e só a terra sai.
            // A parede fortificada já deixou o material encaixado na célula: o item do bloco empilha ou vai para perto.
            if (!empty && !_grid.IsSolid(x, y) && !_grid.SetStored(x, y, StoredItems.Of(item), shade))
                DropItemNear(x, y, StoredItems.Of(item), shade);
            return item;
        }

        /// <summary>O item que o dedo larga: o que a formiga levaria; resíduo depositado volta a ser entulho na mão.</summary>
        static CellMaterial FingerItemOf(CellMaterial material) =>
            material == CellMaterial.Refuse ? CellMaterial.Rubble : CellMaterials.ToCarried(material);

        /// <summary>
        /// Bloco que o dedo quebra. No Normal e no Difícil: material escavável (terra, grama, areia, terra despejada ou
        /// compactada, lama, cascalho, minério), sem reboco, fortificação nem canteiro (a obra do menu Construir quebra), que tenha um lado (4 vizinhas) dando para
        /// o formigueiro; pedra, rocha-mãe, plantas, cogumelo luminoso e resíduos ficam de fora. Com o dedo livre
        /// (<see cref="FreeFinger"/>): qualquer sólido menos a rocha-mãe, a raiz das plantas (<see cref="VegetationSimulation.CanHarvest"/>)
        /// e o pixel de planta já solto, em qualquer lugar, obra, reboco, fortificação e canteiro incluídos.
        /// </summary>
        public bool CanFingerBreak(int x, int y)
        {
            if (!_grid.InBounds(x, y))
                return false;
            CellMaterial material = _grid.Get(x, y);
            if (FreeFinger)
            {
                if (material == CellMaterial.Empty || material == CellMaterial.Bedrock || CellMaterials.IsPlantDebris(material))
                    return false;
                return !CellMaterials.IsPlant(material) || VegetationSimulation.CanHarvest(_grid, x, y);
            }
            if (!CellMaterials.IsDiggable(material) || material == CellMaterial.GlowMushroom ||
                material == CellMaterial.Litter || material == CellMaterial.Compost)
                return false;
            // Parede fortificada (REQ-104) e reboco são trabalho das formigas: o dedo não os desfaz. A obra do menu Construir
            // sem fortificação quebra como terra comum (pedido do desenvolvedor em 2026-12-13).
            if (_grid.GetLining(x, y) != 0 || _grid.GetBedStage(x, y) != BedStage.None ||
                _grid.GetFortify(x, y) != 0)
                return false;
            for (int k = 0; k < 4; k++)
                if (OpensToAnthill(x + Side4X[k], y + Side4Y[k]))
                    return true;
            return false;
        }

        static readonly int[] Side4X = { 1, -1, 0, 0 };
        static readonly int[] Side4Y = { 0, 0, 1, -1 };

        /// <summary>
        /// A célula vazia é do formigueiro: alcançada pelo campo da região da colônia (ou a da rainha) ou, enquanto a rodada de campos (a cada
        /// <see cref="ColonySettings.FieldRebuildInterval"/>) ainda não viu um bloco recém-quebrado, vazia, no solo original
        /// ou abaixo e encostada numa célula alcançada. Assim cliques seguidos abrem um túnel sem esperar a rodada.
        /// </summary>
        bool OpensToAnthill(int x, int y)
        {
            if (!_grid.InBounds(x, y) || _grid.IsSolid(x, y))
                return false;
            if (IsAnthillCell(x, y))
                return true;
            if (y > _grid.GetSurfaceY(x))
                return false;
            for (int k = 0; k < 4; k++)
            {
                int nx = x + Side4X[k], ny = y + Side4Y[k];
                if (_grid.InBounds(nx, ny) && !_grid.IsSolid(nx, ny) && IsAnthillCell(nx, ny))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Célula do formigueiro para o dedo: alcançada pelo campo da região ou ocupada pela rainha. Sem túnel nenhum (região
        /// vazia, o começo do tutorial, REQ-182), vale também a célula da superfície aonde a rainha chega: o primeiro buraco
        /// pode ser aberto em qualquer ponto do chão ao alcance dela.
        /// </summary>
        bool IsAnthillCell(int x, int y)
        {
            if (_colonyField.Get(x, y) != FlowField.Unreachable || IsQueenAt(x, y))
                return true;
            return _colonyField.ReachedCount == 0 && y > _grid.GetSurfaceY(x) && _homeField.Get(x, y) != FlowField.Unreachable;
        }
    }
}
