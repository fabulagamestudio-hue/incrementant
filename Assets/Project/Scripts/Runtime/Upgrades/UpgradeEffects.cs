using System;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.World;

namespace Fabula.Incrementant.Upgrades
{
    /// <summary>
    /// Números das câmaras e galerias do catálogo que os sistemas da colônia consultam (documento 39), calculados de uma vez
    /// a partir de <see cref="UpgradeLevels"/> em <see cref="Recompute"/> (ao comprar e ao carregar o save). Sem nenhum nível
    /// todos valem o neutro (1 para fatores, 0 para somas), então os sistemas leem direto, sem condicional. "Tempo" é fator
    /// sobre uma duração (menor = mais rápido); "Rate" é fator sobre uma velocidade.
    /// </summary>
    public sealed class UpgradeEffects
    {
        UpgradeLevels _levels = new UpgradeLevels();

        // ---- movimento
        public float WorkerSpeedRate, CarrierSpeedRate;
        /// <summary>L+3: carregadora com carga na mão. S+4: soldado em batalha (KI-038).</summary>
        public float CarrierLoadedSpeedRate, SoldierBattleSpeedRate;
        /// <summary>Fora do formigueiro (X0, X+2) e nos túneis batidos (T2).</summary>
        public float OutdoorSpeedRate, TrailSpeedRate;

        // ---- escavar, cortar e carregar
        public float WorkerCutTime, CutterCutTime, DiggerDigTime, AllDigTime, RockBreakTime;
        public int CarrierLoadBonus, DiggerSoilBonus;
        /// <summary>
        /// Linhas de 5 etapas (REQ-080). Operária: fator sobre o tempo de cortar folha (OQF), pegar folha coletável (OQC) e
        /// quebrar bloco (OQB), até o piso de ColonySettings; carga a mais de folha (OCF), água (OCA) e terra (OCT), até 1
        /// abaixo da especialista. Cortadeira: pegar folha coletável (FQC; cortar é <see cref="CutterCutTime"/>, FQF).
        /// Carregadora: carga a mais de água (LCA) e terra (LCT; folha é <see cref="CarrierLoadBonus"/>, LCF).
        /// </summary>
        public float WorkerPickTime, WorkerDigTime, CutterPickTime;
        public int WorkerPlantBonus, WorkerWaterBonus, WorkerSoilBonus, CarrierWaterBonus, CarrierSoilBonus;
        /// <summary>E3: a escavadora tira duas células por carga.</summary>
        public bool WideFront;
        /// <summary>
        /// Escavadora (2026-10-25): quebrar bloco (EQB, em <see cref="DiggerDigTime"/>), carga de terra (ECT, em
        /// <see cref="DiggerSoilBonus"/>), quebra de rocha (câmara ER) e o tempo de quebrar rocha (ERQ, em <see cref="RockBreakTime"/>).
        /// </summary>
        public bool RockBreaking;
        /// <summary>
        /// Fortificação (REQ-104): maior etapa liberada do pincel Fortificar. 0 = pincel travado; 1 = terra (FT), 2 = pedra (FP),
        /// 3 = barra (FM).
        /// </summary>
        public int FortifyTier;

        // ---- cultivo
        /// <summary>Tempo do canteiro (C1, C+1, C+3); <see cref="GardenerBedTime"/> vale a mais com jardineira cuidando (J+1).</summary>
        public float BedTime, GardenerBedTime;
        /// <summary>
        /// Jardineira (2026-10-26): nutrientes a mais por canteiro (JNR), chance de a planta ficar no canteiro (JPL) e de a folha
        /// do orvalho render o dobro de água (JAG). O tempo do canteiro dela é <see cref="GardenerBedTime"/> (JQC) e o ritmo da
        /// gota, <see cref="GardenerDewRate"/> (JQO).
        /// </summary>
        public int BedYieldBonus;
        public float BedKeepPlantChance, DewDoubleChance;
        /// <summary>Nutrientes por planta (C3) e valor de cada entrega (C+2).</summary>
        public float PlantYield, DeliveryValue;
        /// <summary>X+1: plantas de fora crescem mais rápido. X1: plantas cortadas perto da entrada voltam.</summary>
        public float OutdoorGrowthRate;

        // ---- berçário e rainha
        public float LarvaTime, PupaTime, NurseryCellsFactor, NurseryCapacityFactor, AdultSlotCellsFactor;
        public float LayTime, BroodCostFactor, QueenHealthFactor, VitalityFactor;
        /// <summary>VCC: fator sobre as vagas de adulta por célula útil (o espaço por formiga é <see cref="AdultSlotCellsFactor"/>, VEF).</summary>
        public float AdultCapacityFactor;
        readonly float[] _eggCost = new float[Enum.GetValues(typeof(AntRole)).Length];
        /// <summary>
        /// Cuidadora (2026-10-26): fator sobre o tempo com cada cria (NQC), crias a mais que ela cobre (NCR), chance de ovo a
        /// mais na postura (NOV) e mamadas da larva a menos (NAL).
        /// </summary>
        public float CarePauseFactor;
        public int NurseCapacityBonus;
        public float ExtraEggChance;
        public int LarvaFeedingsCut;
        /// <summary>
        /// Escola (REQ-112, 2026-12-05): células a menos por vaga de aluna (ETM, 2 por etapa), fator sobre o tempo da troca (EQT),
        /// alunas a mais que cada cuidadora cobre na Escola (EMS) e a aluna cancelada guarda o progresso (EME).
        /// </summary>
        public int SchoolSlotCellsCut, TeacherCapacityBonus;
        public float SchoolTime;
        public bool SchoolMemory;

        // ---- orvalho, depósito e resíduos
        public float DewDropTime, GardenerDewRate, DewYield;
        public int DewRoomWaterBonus;
        public float StorageCapacityFactor, WasteTime;
        /// <summary>R2: fator sobre o tempo de a terra virar areia e água na área de resíduos.</summary>
        public float DirtWaterTime;

        // ---- obra
        public int DumpOpeningsBonus;

        /// <summary>Q3: a rainha põe ovos mesmo fora da sala dela.</summary>
        public bool QueenLaysAnywhere;

        /// <summary>
        /// Prontidão (SPT e KPT, 2026-10-26; substitui os postos de guarda do M2): no aviso e no ataque, o soldado e a cuspideira
        /// esperam no posto de vigia pintado da classe até um cupim chegar perto.
        /// </summary>
        public bool SoldierReadiness, SpitterReadiness;

        // ---- defesa
        /// <summary>
        /// Soldado (2026-10-26): SDN no dano, SVD na vida, SRG na espera para curar e SVB na velocidade em batalha, cada linha
        /// somando o efeito por nível (<see cref="LineGain"/>).
        /// </summary>
        public float WarningBonusSeconds, WallBreakTime,  SoldierDamageFactor, SoldierHealthFactor, SoldierHealTime;

        /// <summary>
        /// Cuspideira (2026-10-26): KDN no dano do cuspe (soma por nível), KCD no intervalo entre cuspes e KVD na vida (multiplicam
        /// por nível) e KAL nas células a mais de alcance.
        /// </summary>
        public float SpitDamageFactor, SpitTimeFactor, SpitterHealthFactor;
        public int SpitRangeBonus;

        /// <summary>Dedo forte (DDN, 2026-12-07): fator sobre o dano do clique em cupins e no bicho-pau, +20% por nível somado.</summary>
        public float FingerDamageFactor;

        /// <summary>Células a mais que o pincel pode pintar, por ambiente: a linha de área dele (REQ-124, <see cref="UpgradeCatalog.AreaLineOf"/>).</summary>
        readonly int[] _paintCells = new int[PaintBudget.RoomCount];

        /// <summary>Linha Mais salas (TSL1 a TSL4): salas não conectadas a mais em cada ambiente (KI-043).</summary>
        public int PaintRoomsBonus;

        // ---- fazenda de pulgões
        /// <summary>A fazenda existe (pincel liberado e a fazendeira pode ser comprada); desde o documento 49, a câmara PU.</summary>
        public bool FarmUnlocked;
        /// <summary>ARB (Digestão, 2026-12-14; antes +1 pulgão no limite): fator sobre o tempo até o pulgão poder comer de novo.</summary>
        public float AphidDigestTime;
        /// <summary>A1: fator sobre o tempo entre um pulgão novo e o seguinte. A+2: fator sobre o tempo da ordenha.</summary>
        public float AphidBreedTime, MilkTime;
        /// <summary>Z+1 e ZVL (REQ-102): velocidade da fazendeira.</summary>
        public float FarmerSpeedRate;
        /// <summary>ZCG (REQ-102): chance a mais de a ordenha render um cogumelo luminoso.</summary>
        public float MilkMushroomBonus;

        // ---- lixeira (REQ-102)
        /// <summary>
        /// WCF: folhas a mais que a lixeira cobre na sala de folhas. WRT: ritmo a mais que ela dá à folha que toca (somado ao
        /// 4/3 dela). WDS: fator sobre o tempo de ela desmembrar um corpo. WCR: carga a mais de folha, água e terra.
        /// </summary>
        public int MiddenLeafCareBonus, MiddenLoadBonus;
        public float MiddenCareRateBonus, MiddenDismemberTime;

        // ---- minérios, forja e equipamento (REQ-071)
        /// <summary>Pincel do depósito de minério, da fundição, da forja e dos dois armazéns liberado (documento 49: MI, FU, FO, AF, AR).</summary>
        public bool OreStoreUnlocked, SmelterUnlocked, ForgeUnlocked, ArmoryUnlocked, WardrobeUnlocked;
        /// <summary>
        /// REQ-114 (documento 51): UFO e HMA, fator sobre o tempo do forno e o da bigorna. Antes liam as galerias V+1 e Y+1,
        /// fora do catálogo desta branch. A têmpera (HTE) saiu com a durabilidade do equipamento em 2026-12-08.
        /// </summary>
        public float SmeltTime, ForgeTime;
        /// <summary>UVL e HVL: velocidade da fundidora e da ferreira (soma por nível, como a ZVL).</summary>
        public float SmelterSpeedRate, SmithSpeedRate;
        /// <summary>UCG: minérios a mais que a fundidora leva por viagem ao abastecer a fundição.</summary>
        public int SmelterOreBonus;
        /// <summary>UEC: chance de o forno guardar a serapilheira ao fundir. HAP: chance de a bigorna devolver a 2ª barra.</summary>
        public float FuelKeepChance, BarReturnChance;
        /// <summary>
        /// Cozinheira (REQ-119): CVL na velocidade (soma por nível), CMX no tempo de cozimento, CTP na chance de a panela render
        /// 2 nutrientes melhores (+8 pontos por etapa) e CEC na chance de a estação guardar a areia e a água (+10 por etapa).
        /// </summary>
        public float CookSpeedRate, CookTime, DoubleMealChance, StoveKeepChance;
        /// <summary>
        /// Médica (REQ-144): MVL na velocidade (soma por nível), MRP no tempo de cura do hospital e MDE na chance de a dose
        /// sair de graça (+10 pontos por etapa).
        /// </summary>
        public float MedicSpeedRate, TreatTime, FreeDoseChance;
        /// <summary>
        /// Equipamento (pedido do desenvolvedor em 2026-12-07; antes as galerias E+4, S+5 e O+4, fora desta branch). EAF: fator
        /// sobre o tempo de cavar de quem tem ferramenta. ERO: fator sobre o tempo de quebrar rocha de quem tem ferramenta.
        /// EGU: fator sobre o dano de quem tem arma (soma por nível). EBL: fator sobre o dano recebido de quem tem armadura.
        /// </summary>
        public float SharpToolTime, ToolRockTime, WeaponDamageBoost, ArmorTakenBoost;
        /// <summary>EVA: parte do dano causado com arma que volta como vida (+2% por nível). EES: parte do dano recebido com
        /// armadura que volta para quem mordeu (dano espelho, +5% por nível).</summary>
        public float WeaponLifesteal, ArmorMirror;

        /// <summary>
        /// Melhorias globais da rainha (REQ-152, 2026-12-07), +3% por nível somado em todas as formigas de todas as classes:
        /// RVL na velocidade, RQB no tempo de quebrar bloco (fator, menor = mais rápido), RDF no dano recebido (fator; vale
        /// também para a rainha), RAT no dano de mordida e de cuspe e RVD na vida máxima (também a da rainha).
        /// </summary>
        public float GlobalSpeedRate, GlobalBreakTime, GlobalTakenFactor, GlobalDamageFactor, GlobalHealthFactor;

        /// <summary>Células que a linha de área soma ao limite do ambiente (REQ-124): +50 por nível, até +1250.</summary>
        public int PaintCellsBonus(PaintRoom room) => _paintCells[(int)room];

        readonly float[] _emptyBreakCut = new float[256];

        /// <summary>
        /// Quanto as linhas de aproveitamento (BTE, BRO…; <see cref="UpgradeCatalog.BlockLineOf"/>) tiram da chance de o bloco
        /// quebrado não render nada: 0,06 por nível, 0,6 com a linha completa. 0 no material sem linha.
        /// </summary>
        public float EmptyBreakCut(CellMaterial material) => _emptyBreakCut[(int)material];

        /// <summary>Fator sobre o custo do ovo da classe (VO, VF, VL, VE, VJ, VN); 1 nas classes sem galeria.</summary>
        public float EggCostFactor(AntRole role) => _eggCost[(int)role];

        public UpgradeLevels Levels => _levels;

        public UpgradeEffects()
        {
            Recompute(_levels);
        }

        public bool Owns(string id) => _levels.Level(id) > 0;

        // Id fora da tabela (documento 49 apagou o catálogo antigo): o efeito fica neutro, 1 nos fatores e 0 nas somas.
        float M(string id) => UpgradeCatalog.Find(id) != null ? _levels.Multiplier(id) : 1f;

        /// <summary>Soma que a galeria aditiva dá acima do valor base (L+1: +1 por nível).</summary>
        float Extra(string id) =>
            UpgradeCatalog.Find(id) is UpgradeDef def ? UpgradeCatalog.ValueAt(def, _levels.Level(id)) - def.Base : 0f;

        /// <summary>Produto dos fatores das 5 etapas da linha (velocidade).</summary>
        float Line(string line)
        {
            float factor = 1f;
            for (int k = 1; k <= 5; k++)
                factor *= M(line + k);
            return factor;
        }

        /// <summary>
        /// 1 mais a soma do que cada etapa da linha dá acima de 1 (dano e vida do soldado: +10% por nível são +100% com tudo,
        /// e não os 2,5× que <see cref="Line"/> daria multiplicando as etapas).
        /// </summary>
        float LineGain(string line)
        {
            float gain = 1f;
            for (int k = 1; k <= 5; k++)
                gain += M(line + k) - 1f;
            return gain;
        }

        /// <summary>Soma das 5 etapas da linha (carga).</summary>
        int LineSum(string line)
        {
            float sum = 0f;
            for (int k = 1; k <= 5; k++)
                sum += Extra(line + k);
            return (int)Math.Round(sum);
        }

        readonly bool[] _roomUnlocked = new bool[PaintBudget.RoomCount];

        /// <summary>
        /// O pincel da sala está liberado (documento 49): a câmara que a libera é inicial ou foi comprada. Sala que nenhuma câmara
        /// libera é livre.
        /// </summary>
        public bool RoomUnlocked(PaintRoom room) => _roomUnlocked[(int)room];

        public void Recompute(UpgradeLevels levels)
        {
            _levels = levels;
            for (int i = 0; i < _roomUnlocked.Length; i++)
            {
                UpgradeDef unlocker = UpgradeCatalog.UnlockerOf((PaintRoom)i);
                _roomUnlocked[i] = unlocker == null || unlocker.Initial || Owns(unlocker.Id);
            }
            bool x0 = Owns("X0"), t2 = Owns("T2");

            WorkerSpeedRate = M("OP"); // documento 49 (antes O+1); o teto é ColonySettings.WorkerMaxSpeedRate
            CarrierSpeedRate = M("L+2");
            CarrierLoadedSpeedRate = M("L+3");
            SoldierBattleSpeedRate = LineGain("SVB"); // 2026-10-26 (antes S+4)
            OutdoorSpeedRate = (x0 ? 1.1f : 1f) * M("X+2");
            TrailSpeedRate = t2 ? 1.1f : 1f;

            WorkerCutTime = Line("OQF"); // REQ-080 (antes O+3)
            WorkerPickTime = Line("OQC");
            CutterCutTime = Line("FQF"); // REQ-080 (antes F+1)
            CutterPickTime = Line("FQC");
            DiggerDigTime = Line("EQB"); // 2026-10-25 (antes E+1)
            WorkerDigTime = Line("OQB");
            AllDigTime = M("T+2");
            RockBreaking = Owns("ER");
            FortifyTier = Owns("FM") ? 3 : Owns("FP") ? 2 : Owns("FT") ? 1 : 0;
            RockBreakTime = Line("ERQ"); // antes E+3
            CarrierLoadBonus = LineSum("LCF"); // REQ-080 (antes L+1)
            CarrierWaterBonus = LineSum("LCA");
            CarrierSoilBonus = LineSum("LCT");
            WorkerPlantBonus = LineSum("OCF");
            WorkerWaterBonus = LineSum("OCA");
            WorkerSoilBonus = LineSum("OCT");
            DiggerSoilBonus = LineSum("ECT"); // antes E+2
            WideFront = Owns("E3");

            BedTime = (Owns("C1") ? 1f / 1.3f : 1f) / M("C+1") * M("C+3");
            GardenerBedTime = 1f / M("J+1") * Line("JQC"); // 2026-10-26
            BedYieldBonus = LineSum("JNR");
            BedKeepPlantChance = 0.1f * LineSum("JPL");
            PlantYield = Owns("C3") ? 1.2f : 1f;
            DeliveryValue = M("C+2");
            OutdoorGrowthRate = M("X+1");

            LarvaTime = (Owns("B1") ? 0.8f : 1f) * M("B+1");
            PupaTime = (Owns("B2") ? 0.8f : 1f) * M("B+1");
            NurseryCellsFactor = M("B+2");
            NurseryCapacityFactor = Owns("B3") ? 1.5f : 1f;
            AdultSlotCellsFactor = M("H+1") * Line("VEF");
            AdultCapacityFactor = Line("VCC");
            for (int i = 0; i < _eggCost.Length; i++)
                _eggCost[i] = 1f;
            _eggCost[(int)AntRole.Worker] = M("VO");
            _eggCost[(int)AntRole.Cutter] = M("VF");
            _eggCost[(int)AntRole.Carrier] = M("VL");
            _eggCost[(int)AntRole.Digger] = M("VE");
            _eggCost[(int)AntRole.Gardener] = M("VJ");
            _eggCost[(int)AntRole.Nurse] = M("VN");
            _eggCost[(int)AntRole.Soldier] = M("VS"); // 2026-10-26
            _eggCost[(int)AntRole.Spitter] = M("VK");
            _eggCost[(int)AntRole.Midden] = M("VW"); // REQ-102
            _eggCost[(int)AntRole.Farmer] = M("VZ");
            _eggCost[(int)AntRole.Smelter] = M("VU"); // REQ-114
            _eggCost[(int)AntRole.Smith] = M("VH");
            _eggCost[(int)AntRole.Cook] = M("VC"); // REQ-119
            _eggCost[(int)AntRole.Medic] = M("VM"); // REQ-144
            MiddenLeafCareBonus = LineSum("WCF");
            MiddenCareRateBonus = LineGain("WRT") - 1f;
            MiddenDismemberTime = Line("WDS");
            MiddenLoadBonus = LineSum("WCR");
            LayTime = M("Q+1");
            BroodCostFactor = Owns("N3") ? Math.Max(0.6f, M("Q+2") - 0.1f) : M("Q+2");
            QueenHealthFactor = M("Q+3");
            VitalityFactor = M("O+2");
            CarePauseFactor = Line("NQC"); // 2026-10-26 (antes N+1)
            NurseCapacityBonus = LineSum("NCR"); // antes N+2
            ExtraEggChance = 0.05f * LineSum("NOV");
            LarvaFeedingsCut = LineSum("NAL");
            SchoolSlotCellsCut = 2 * LineSum("ETM");
            SchoolTime = Line("EQT");
            TeacherCapacityBonus = LineSum("EMS");
            SchoolMemory = Owns("EME");

            DewDropTime = M("G+1");
            GardenerDewRate = M("J+2") * Line("JQO"); // 2026-10-26
            DewDoubleChance = 0.1f * LineSum("JAG");
            DewYield = Owns("G1") ? 2f : 1f;
            DewRoomWaterBonus = (int)Math.Round(Extra("G+2"));
            StorageCapacityFactor = (Owns("D1") ? 1.5f : 1f) * M("D+1");
            WasteTime = Owns("R1") ? 0.5f : 1f;
            DirtWaterTime = Owns("R2") ? 0.5f : 1f;

            DumpOpeningsBonus = Owns("T1") ? 2 : 0;
            QueenLaysAnywhere = Owns("Q3");

            WarningBonusSeconds = (Owns("M0") ? 4f : 0f) + Extra("M+2");
            WallBreakTime = M("M+1");
            SoldierDamageFactor = LineGain("SDN"); // 2026-10-26 (antes S+1, S+2, S+3 e M2)
            SoldierHealthFactor = LineGain("SVD");
            SoldierHealTime = LineGain("SRG");
            SoldierReadiness = Owns("SPT");
            SpitDamageFactor = LineGain("KDN");
            SpitTimeFactor = Line("KCD");
            SpitterHealthFactor = Line("KVD");
            SpitRangeBonus = LineSum("KAL");
            SpitterReadiness = Owns("KPT");
            FingerDamageFactor = LineGain("DDN");
            for (int m = 0; m < _emptyBreakCut.Length; m++)
                _emptyBreakCut[m] = UpgradeCatalog.BlockLineOf((CellMaterial)m) is string block ? 1f - LineGain(block) : 0f;

            for (int r = 0; r < _paintCells.Length; r++)
                _paintCells[r] = UpgradeCatalog.AreaLineOf((PaintRoom)r) is string area ? LineSum(area) : 0;
            PaintRoomsBonus = LineSum(UpgradeCatalog.RoomsLine);

            FarmUnlocked = RoomUnlocked(PaintRoom.Farm);
            AphidDigestTime = Line("ARB"); // REQ-102: ARB, ANH, ZOR, ZVL e ZCG
            AphidBreedTime = (Owns("A1") ? 0.5f : 1f) * Line("ANH");
            MilkTime = M("A+2") * Line("ZOR");
            FarmerSpeedRate = M("Z+1") * LineGain("ZVL");
            MilkMushroomBonus = 0.05f * LineSum("ZCG");

            OreStoreUnlocked = RoomUnlocked(PaintRoom.OreStore);
            SmelterUnlocked = RoomUnlocked(PaintRoom.Smelter);
            ForgeUnlocked = RoomUnlocked(PaintRoom.Forge);
            ArmoryUnlocked = RoomUnlocked(PaintRoom.Armory);
            WardrobeUnlocked = RoomUnlocked(PaintRoom.Wardrobe);
            SmeltTime = Line("UFO"); // REQ-114 (antes V+1 e Y+1)
            ForgeTime = Line("HMA");
            SmelterSpeedRate = LineGain("UVL");
            SmithSpeedRate = LineGain("HVL");
            SmelterOreBonus = LineSum("UCG");
            FuelKeepChance = 0.1f * LineSum("UEC");
            BarReturnChance = 0.08f * LineSum("HAP");
            CookSpeedRate = LineGain("CVL"); // REQ-119
            CookTime = Line("CMX");
            DoubleMealChance = 0.08f * LineSum("CTP");
            StoveKeepChance = 0.1f * LineSum("CEC");
            MedicSpeedRate = LineGain("MVL"); // REQ-144
            TreatTime = Line("MRP");
            FreeDoseChance = 0.1f * LineSum("MDE");
            SharpToolTime = Line("EAF");
            ToolRockTime = Line("ERO");
            WeaponDamageBoost = LineGain("EGU");
            WeaponLifesteal = LineGain("EVA") - 1f;
            ArmorTakenBoost = Line("EBL");
            ArmorMirror = LineGain("EES") - 1f;
            GlobalSpeedRate = LineGain("RVL"); // REQ-152
            GlobalBreakTime = LineGain("RQB");
            GlobalTakenFactor = LineGain("RDF");
            GlobalDamageFactor = LineGain("RAT");
            GlobalHealthFactor = LineGain("RVD");
        }
    }
}
