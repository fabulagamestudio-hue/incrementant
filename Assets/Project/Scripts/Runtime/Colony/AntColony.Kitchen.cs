using System.Collections.Generic;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using Fabula.Incrementant.World;
using UnityEngine;

namespace Fabula.Incrementant.Colony
{
    /// <summary>O que a estação da cozinha pede agora (um item ou trabalho por vez).</summary>
    public enum StoveNeed : byte
    {
        None,
        /// <summary>Obra: pedra (item de rocha).</summary>
        BuildStone,
        /// <summary>Obra: areia.</summary>
        BuildSand,
        /// <summary>Obra: água.</summary>
        BuildWater,
        /// <summary>Carga: areia.</summary>
        Sand,
        /// <summary>Carga: água.</summary>
        Water,
        /// <summary>Carga: nutriente comum (o melhor não volta à cozinha).</summary>
        Nutrient,
        /// <summary>Carregada: espera alguém cozinhar ao lado dela.</summary>
        Cook,
    }

    /// <summary>
    /// Estação da cozinha (REQ-117): bloco de 3 × 2 células solto no vão da cozinha, como a bigorna na forja
    /// (<see cref="WorkshopSite"/>, <see cref="FurnaceSide.Room"/>). Construída com 3 pedras, 1 areia e 1 água; carregada com
    /// 1 areia, 1 água e 1 nutriente, cozinha com uma formiga ao lado e dá 1 nutriente melhor. As células continuam com o
    /// material delas; a estação é um dado da colônia por cima delas.
    /// </summary>
    public sealed class Stove
    {
        /// <summary>Itens da obra (suposição do agente, no molde da bigorna): 3 pedras, 1 areia e 1 água.</summary>
        public const int StoneCost = 3, SandCost = 1, WaterCost = 1;

        public int MouthX { get; internal set; }
        public int MouthY { get; internal set; }
        public FurnaceSide Side { get; internal set; }
        /// <summary>Itens da obra já entregues.</summary>
        public int Stone { get; internal set; }
        public int BuildSand { get; internal set; }
        public int BuildWater { get; internal set; }
        /// <summary>Carga da receita (decisão do desenvolvedor em 2026-12-05: 1 areia + 1 água + 1 nutriente).</summary>
        public bool Sand { get; internal set; }
        public bool Water { get; internal set; }
        public bool Nutrient { get; internal set; }
        /// <summary>Segundos do cozimento em curso (não vai para o save: recomeça do zero).</summary>
        public float Timer { get; internal set; }
        /// <summary>Formiga que está buscando ou levando algo para esta estação (não vai para o save).</summary>
        internal Ant Claimant;
        /// <summary>Formiga que cozinha nesta estação neste passo (não vai para o save).</summary>
        internal Ant Cook;
        /// <summary>Cozinheira que mexe outra estação perto desta e a faz cozinhar junto (refeito a cada passo; não vai para o save).</summary>
        internal Ant Helper;
        /// <summary>Reservada no grupo de uma cozinheira que ainda a carrega (refeito a cada passo; não vai para o save).</summary>
        internal bool Locked;

        public bool Built => Stone >= StoneCost && BuildSand >= SandCost && BuildWater >= WaterCost;

        /// <summary>Areia, água e nutriente na panela.</summary>
        public bool Loaded => Sand && Water && Nutrient;

        /// <summary>O cozimento anda agora: alguém mexe ao lado ou uma cozinheira perto a cozinha junto (o desenho do brilho e da barra).</summary>
        public bool Cooking => Loaded && (Stirs(Cook) || Stirs(Helper));

        /// <summary>A formiga está ao lado de uma estação, mexendo.</summary>
        internal static bool Stirs(Ant ant) => ant != null && ant.State == AntState.Cooking && ant.Interacting;

        public StoveNeed Need
        {
            get
            {
                if (!Built)
                    return Stone < StoneCost ? StoveNeed.BuildStone : BuildSand < SandCost ? StoveNeed.BuildSand : StoveNeed.BuildWater;
                if (!Sand)
                    return StoveNeed.Sand;
                if (!Water)
                    return StoveNeed.Water;
                return Nutrient ? StoveNeed.Cook : StoveNeed.Nutrient;
            }
        }

        public Vector2Int Mouth => new Vector2Int(MouthX, MouthY);

        /// <summary>Célula do vão em frente à boca, de onde a formiga trabalha.</summary>
        public Vector2Int Access => Mouth + WorkshopSite.Normal(Side);

        /// <summary>Célula <paramref name="k"/> (0 a 5) da estação: 0-2 a frente, 3-5 a de trás.</summary>
        public Vector2Int Cell(int k) => WorkshopSite.Cell(Mouth, Side, k);

        /// <summary>Registro do save (versão 38).</summary>
        public AntColony.StoveRecord ToRecord() => new AntColony.StoveRecord
        {
            X = MouthX, Y = MouthY, Stone = (byte)Stone, BuildSand = (byte)BuildSand, BuildWater = (byte)BuildWater,
            Load = (byte)((Sand ? 1 : 0) | (Water ? 2 : 0) | (Nutrient ? 4 : 0)),
        };
    }

    /// <summary>
    /// Cozinha e cozinheira (REQ-117, pedido do desenvolvedor em 2026-12-05): na cozinha pintada, as estações (1 a cada
    /// <see cref="CellsPerStove"/> células de vão, cortadas como as bigornas) misturam 1 areia, 1 água e 1 nutriente num
    /// nutriente melhor, que vale <see cref="RichNutrientValue"/> vezes o comum quando a rainha o come e volta ao depósito de
    /// nutrientes. A cozinheira e a operária comum constroem, carregam e cozinham. O nutriente comum vai à cozinha pela lista de
    /// destinos (<see cref="RouteTarget.Kitchen"/>). Guia: <c>Colony/KitchenGuide.md</c>.
    /// </summary>
    public sealed partial class AntColony
    {
        /// <summary>Células de vão da cozinha por estação (suposição do agente, igual a <see cref="CellsPerAnvil"/>).</summary>
        public const int CellsPerStove = 12;
        /// <summary>Segundos para cozinhar uma receita, com alguém ao lado (suposição do agente).</summary>
        public const float CookSeconds = 12f;
        /// <summary>Quantos nutrientes comuns o nutriente melhor vale na rainha (decisão do desenvolvedor em 2026-12-05).</summary>
        public const int RichNutrientValue = 5;

        /// <summary>Quantos nutrientes comuns vale um cogumelo luminoso entregue à rainha (pedido do desenvolvedor em 2026-12-09).</summary>
        public const int MushroomNutrientValue = 15;
        /// <summary>Estações a mais que a cozinheira faz cozinhar enquanto mexe uma (pedido do desenvolvedor em 2026-12-07: 3 ao todo).</summary>
        public const int CookExtraStoves = 2;
        /// <summary>
        /// Alcance, em células de boca a boca, das estações que a cozinheira cozinha junto (suposição do agente: o corte põe
        /// as estações a 4 células, então cobre as duas vizinhas de cada lado).
        /// </summary>
        public const int CookReach = 8;
        /// <summary><see cref="Ant.FarmItem"/> de quem busca nutriente para a estação (não é item da grade: vai na boca).</summary>
        internal const byte StoveNutrient = 254;
        // Campos dos itens guardados: 0 pedra, 1 areia, 2 água.
        const int StoveItemKinds = 3;

        readonly List<Stove> _stoves = new List<Stove>();
        readonly Dictionary<int, Stove> _stoveAt = new Dictionary<int, Stove>();
        readonly HashSet<int> _stoveCells = new HashSet<int>();
        int _stoveMarks = -1, _stoveStructure = -1;
        bool _stoveDirty = true;
        FlowField _stoveSiteField;
        bool _stoveSiteIdle = true;
        readonly FlowField[] _stoveItemFields = new FlowField[StoveItemKinds];
        readonly bool[] _stoveItemIdle = { true, true, true };
        readonly List<int>[] _stoveItemSources = { new List<int>(), new List<int>(), new List<int>() };
        readonly List<int> _stoveSiteSources = new List<int>();
        // Nutrientes comuns que a cozinha pode receber (refeito com o campo dos nutrientes).
        readonly List<int> _stoveNutrientSources = new List<int>();
        FlowField _stoveNutrientField;
        bool _stoveNutrientIdle = true;
        /// <summary>Alguma estação pede nutriente (da última rodada de campos).</summary>
        bool _stoveWantsNutrient;
        /// <summary>Estações prontas sem nutriente (da última rodada de campos): tantos nutrientes comuns ficam fora do campo da rainha.</summary>
        int _stoveNutrientDemand;
        /// <summary>Alguma estação pede areia ou água para cozinhar, pela lista de destinos (da última rodada de campos).</summary>
        bool _stoveWantsSand, _stoveWantsWater;
        /// <summary>Por campo de item (0 pedra, 1 areia, 2 água): pode tirar do depósito do tipo (ver <see cref="RouteTakes"/>).</summary>
        readonly bool[] _stoveFromDepot = { true, true, true };

        /// <summary>Estações e lugares de estação (prontos ou em obra).</summary>
        public IReadOnlyList<Stove> Stoves => _stoves;

        /// <summary>Estações prontas.</summary>
        public int BuiltStoves
        {
            get
            {
                int n = 0;
                foreach (Stove s in _stoves)
                    n += s.Built ? 1 : 0;
                return n;
            }
        }

        /// <summary>Estações terminadas desde o começo do mapa (não vai para o save).</summary>
        public int StovesBuilt { get; private set; }

        /// <summary>Nutrientes melhores cozinhados desde o começo do mapa (não vai para o save).</summary>
        public int MealsCooked { get; private set; }

        /// <summary>Parte feita do cozimento em curso (0 a 1), para a barra de progresso.</summary>
        public float CookProgress(Stove s) => s.Loaded ? Mathf.Clamp01(s.Timer / Mathf.Max(0.01f, CookDuration)) : 0f;

        /// <summary>Segundos de um cozimento com as compras: <see cref="CookSeconds"/> × a Colher ágil (CMX, REQ-119).</summary>
        float CookDuration => CookSeconds * Effects.CookTime * WorkshopTimeScale;

        /// <summary>Estação ou lugar de estação que ocupa a célula (null = nenhuma).</summary>
        public Stove StoveAt(int x, int y)
        {
            if (!_grid.InBounds(x, y) || !_stoveCells.Contains(_grid.ToIndex(x, y)))
                return null;
            foreach (Stove s in _stoves)
                for (int k = 0; k < 6; k++)
                    if (s.Cell(k) == new Vector2Int(x, y))
                        return s;
            return null;
        }

        // ---------------------------------------------------------------- destinos

        /// <summary>
        /// A cozinha recebe nutriente pela lista de destinos (REQ-116): ligada, com a rainha desligada ou depois dela. Com a rainha
        /// antes, ela come tudo e a cozinha não recebe.
        /// </summary>
        bool KitchenRouted =>
            Routing.IsEnabled(RouteTarget.Kitchen) &&
            (!Routing.IsEnabled(RouteTarget.Queen) || Routing.Before(RouteTarget.Kitchen, RouteTarget.Queen));

        /// <summary>A cozinha também tira do depósito de nutrientes, a não ser que o depósito (ligado) venha antes dela na lista.</summary>
        bool KitchenTakesFromDepot =>
            !Routing.IsEnabled(RouteTarget.NutrientDepot) || Routing.Before(RouteTarget.Kitchen, RouteTarget.NutrientDepot);

        /// <summary>O nutriente da célula pode ir à cozinha: comum, fora do depósito (ou nele, se a cozinha vem antes).</summary>
        bool StoveCanTakeNutrient(int x, int y) =>
            _grid.HasNutrient(x, y) && !_grid.IsRichNutrient(x, y) &&
            (_grid.GetStorageRoom(x, y) != StorageKind.Nutrients || KitchenTakesFromDepot);

        /// <summary>
        /// Nutrientes comuns que ficam para a cozinha nesta rodada (ela vem antes da rainha na lista): um por estação pronta sem
        /// nutriente. A rainha não é alimentada com eles.
        /// </summary>
        int KitchenNutrientReserve => KitchenRouted ? _stoveNutrientDemand : 0;

        /// <summary>Destino da cozinha na lista do item (areia ou água).</summary>
        static RouteTarget KitchenRouteOf(byte item) => item == StoredItems.Water ? RouteTarget.KitchenWater : RouteTarget.KitchenSand;

        /// <summary>
        /// A estação pode pedir isto agora pela lista de destinos (pedido do desenvolvedor em 2026-12-06): a areia e a água de
        /// cozinhar só com a cozinha ligada na lista do item e sem a área de terra fofa antes dela buscando o mesmo item. A obra
        /// da estação e o nutriente não dependem destas listas.
        /// </summary>
        bool StoveNeedRouted(StoveNeed need)
        {
            byte item;
            if (need == StoveNeed.Sand)
                item = StoredItems.Sand;
            else if (need == StoveNeed.Water)
                item = StoredItems.Water;
            else
                return true;
            RouteTarget kitchen = KitchenRouteOf(item), soil = SoilRouteOf(item);
            if (!Routing.IsEnabled(kitchen))
                return false;
            bool soilPulling = item == StoredItems.Water ? !_soilWaterIdle : !_soilSandIdle;
            return !(soilPulling && Routing.IsEnabled(soil) && Routing.Before(soil, kitchen));
        }

        /// <summary>Campo até os nutrientes que a cozinha pode receber; roda no fim de <see cref="SplitNutrientSources"/>.</summary>
        void BuildStoveNutrientField(List<int> ready)
        {
            _stoveNutrientSources.Clear();
            if (_stoveWantsNutrient && KitchenRouted)
            {
                int w = _grid.Width;
                foreach (int i in ready)
                    if (StoveCanTakeNutrient(i % w, i / w))
                        _stoveNutrientSources.Add(i);
            }
            if (_stoveNutrientSources.Count > 0)
            {
                _stoveNutrientField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_stoveNutrientField, _stoveNutrientSources);
                _stoveNutrientIdle = false;
            }
            else if (!_stoveNutrientIdle)
            {
                _stoveNutrientField.Invalidate();
                _stoveNutrientIdle = true;
            }
        }

        // ---------------------------------------------------------------- lugares

        /// <summary>Relê os lugares quando a pintura ou o terreno mudam, como <see cref="CollectAnvils"/>.</summary>
        void CollectStoves()
        {
            if (_grid.MarkVersion == _stoveMarks && _grid.StructureVersion == _stoveStructure)
                return;
            _stoveMarks = _grid.MarkVersion;
            _stoveStructure = _grid.StructureVersion;

            int cap = CollectRoomFronts(StorageKind.Kitchen) / CellsPerStove;
            int built = BuiltStoves, unbuiltKept = 0;
            for (int i = _stoves.Count - 1; i >= 0; i--)
            {
                Stove s = _stoves[i];
                bool keep = s.Built ? StructureStands(s.Mouth, s.Side) : IsStructureSpot(s.Mouth, s.Side, StorageKind.Kitchen, ignoreTaken: true);
                if (keep && !s.Built && built + ++unbuiltKept > cap)
                    keep = false;
                if (!keep)
                    RemoveStove(i);
            }
            RebuildStoveCells();

            CutRoomSites(StorageKind.Kitchen, _stoves.Count, cap, AddStoveSite);
            _furnaceFronts.Clear();
        }

        void AddStoveSite(Vector2Int mouth)
        {
            var s = new Stove { MouthX = mouth.x, MouthY = mouth.y, Side = FurnaceSide.Room };
            if (PrebuiltWorkshops)
            {
                s.Stone = Stove.StoneCost;
                s.BuildSand = Stove.SandCost;
                s.BuildWater = Stove.WaterCost;
                StovesBuilt++;
            }
            _stoves.Add(s);
            AddStoveCells(s);
            _stoveDirty = true;
            ClearStructureCells(mouth);
        }

        void AddStoveCells(Stove s)
        {
            _stoveAt[_grid.ToIndex(s.MouthX, s.MouthY)] = s;
            for (int k = 0; k < 6; k++)
            {
                Vector2Int c = s.Cell(k);
                if (_grid.InBounds(c.x, c.y))
                    _stoveCells.Add(_grid.ToIndex(c.x, c.y));
            }
        }

        void RebuildStoveCells()
        {
            _stoveAt.Clear();
            _stoveCells.Clear();
            foreach (Stove s in _stoves)
                AddStoveCells(s);
        }

        /// <summary>Tira a estação da lista e devolve no chão o que ela tinha (obra e carga; o nutriente volta como nutriente).</summary>
        void RemoveStove(int index)
        {
            Stove s = _stoves[index];
            _stoves.RemoveAt(index);
            Vector2Int at = s.Access;
            if (!_grid.InBounds(at.x, at.y))
                at = s.Mouth;
            if (PrebuiltWorkshops)
                s.Stone = s.BuildSand = s.BuildWater = 0; // a obra veio pronta: não devolve material
            for (int i = 0; i < s.Stone; i++)
                DropItemNear(at.x, at.y, StoredItems.Of(CellMaterial.Rock), 128);
            for (int i = 0; i < s.BuildSand + (s.Sand ? 1 : 0); i++)
                DropItemNear(at.x, at.y, StoredItems.Sand, 128);
            for (int i = 0; i < s.BuildWater + (s.Water ? 1 : 0); i++)
                DropItemNear(at.x, at.y, StoredItems.Water, 128);
            if (s.Nutrient)
                DropNutrientNear(at.x, at.y);
            _stoveDirty = true;
        }

        // ---------------------------------------------------------------- cozimento

        /// <summary>
        /// A estação carregada só cozinha com alguém ao lado (<see cref="AntState.Cooking"/>, como a forja): depois de
        /// <see cref="CookSeconds"/> × o ritmo da sala, a carga vira o nutriente melhor, que sai na boca de quem cozinhou.
        /// </summary>
        void TickStoves(float deltaTime)
        {
            AssignStoveHelpers();
            foreach (Stove s in _stoves)
            {
                // Quem mexe ao lado tem a vez; sem ninguém, a cozinheira que mexe outra estação perto.
                Ant cook = Stove.Stirs(s.Cook) ? s.Cook : Stove.Stirs(s.Helper) ? s.Helper : null;
                if (!s.Loaded || cook == null)
                    continue;
                Vector2Int at = s.Access;
                s.Timer += deltaTime * (_grid.InBounds(at.x, at.y) ? RoomRate(at.x, at.y) : 1f); // REQ-110: sala incompleta, no corte
                if (s.Timer < CookDuration)
                    continue;
                // REQ-119: a receita econômica (CEC) guarda a areia e a água, e a estação já pede só o nutriente; o tempero
                // (CTP) faz a panela render 2 nutrientes melhores, que a cozinheira leva juntos na boca.
                bool keep = Effects.StoveKeepChance > 0f && _rng.NextDouble() < Effects.StoveKeepChance;
                int meals = (Effects.DoubleMealChance > 0f && _rng.NextDouble() < Effects.DoubleMealChance ? 2 : 1) * YieldScale;
                s.Sand = s.Water = keep;
                s.Nutrient = false;
                s.Timer = 0f;
                MealsCooked++;
                _stoveDirty = true;
                Emit(SfxId.Build, s.MouthX, s.MouthY);
                EmitFx(FxId.NutrientGain, s.MouthX, s.MouthY);
                cook.Interacting = false;
                cook.NutrientLoad = meals;
                cook.RichLoad = meals;
                StartRichDelivery(cook);
            }
        }

        /// <summary>
        /// A cozinheira que mexe uma estação também faz cozinhar até <see cref="CookExtraStoves"/> estações carregadas sem
        /// ninguém, a até <see cref="CookReach"/> células da boca que ela mexe, as mais perto primeiro (pedido do desenvolvedor em 2026-12-07).
        /// A operária comum continua só com a dela.
        /// </summary>
        void AssignStoveHelpers()
        {
            foreach (Stove s in _stoves)
                s.Helper = null;
            foreach (Stove own in _stoves)
            {
                Ant cook = own.Cook;
                if (!own.Loaded || cook == null || cook.Role != AntRole.Cook || !Stove.Stirs(cook))
                    continue;
                for (int n = 0; n < CookExtraStoves; n++)
                {
                    Stove best = null;
                    int bestDistance = CookReach + 1;
                    foreach (Stove s in _stoves)
                    {
                        if (s == own || !s.Loaded || s.Helper != null || Stove.Stirs(s.Cook))
                            continue;
                        // Medido da boca que ela mexe (não da formiga, que pode estar de qualquer lado dela).
                        int d = Mathf.Max(Mathf.Abs(s.MouthX - own.MouthX), Mathf.Abs(s.MouthY - own.MouthY));
                        if (d < bestDistance)
                        {
                            best = s;
                            bestDistance = d;
                        }
                    }
                    if (best == null)
                        break;
                    best.Helper = cook;
                }
            }
        }

        /// <summary>Estação que outra cozinheira já faz cozinhar de perto: ninguém precisa ir mexer nela.</summary>
        static bool HelpedStove(Stove s) => Stove.Stirs(s.Helper);

        /// <summary>
        /// O nutriente melhor sai na boca e segue a lista dele (REQ-149; padrão: depósito de nutrientes, depois a rainha); sem
        /// depósito recebendo, vai à rainha; com a rainha também desligada na lista do melhor, fica no chão ao lado.
        /// </summary>
        void StartRichDelivery(Ant ant)
        {
            ant.FarmItem = StoredItems.None;
            ant.StoreTarget = _richDepotFeeds ? StorageKind.Nutrients : StorageKind.None;
            if (ant.StoreTarget == StorageKind.None && !RichQueenRouted)
            {
                DropNutrientLoad(ant);
                ant.State = AntState.Idle;
                return;
            }
            ant.State = AntState.Delivering;
        }

        // ---------------------------------------------------------------- campos

        bool StoveStale => _stoveDirty;

        /// <summary>Campos das estações (etapa dos depósitos): até a frente das estações com pedido e até os itens de cada pedido.</summary>
        void BuildStoveFields()
        {
            CollectStoves();
            _stoveDirty = false;
            _stoveSiteSources.Clear();
            _stoveWantsNutrient = false;
            _stoveNutrientDemand = 0;
            _stoveWantsSand = _stoveWantsWater = false;
            var wanted = new bool[StoveItemKinds];
            bool buildSand = false, buildWater = false;
            foreach (Stove s in _stoves)
            {
                StoveNeed need = s.Need;
                if (need == StoveNeed.None || !StoveNeedRouted(need))
                    continue;
                _stoveWantsSand |= need == StoveNeed.Sand;
                _stoveWantsWater |= need == StoveNeed.Water;
                buildSand |= need == StoveNeed.BuildSand;
                buildWater |= need == StoveNeed.BuildWater;
                Vector2Int at = s.Access;
                if (!_grid.InBounds(at.x, at.y) || !_walkability.IsWalkable(at.x, at.y))
                    continue;
                // Estação pronta ainda sem o nutriente: ele fica reservado mesmo enquanto ela espera a areia ou a água.
                if (s.Built && !s.Nutrient)
                    _stoveNutrientDemand++;
                _stoveSiteSources.Add(_grid.ToIndex(at.x, at.y));
                switch (need)
                {
                    case StoveNeed.BuildStone: wanted[0] = true; break;
                    case StoveNeed.BuildSand:
                    case StoveNeed.Sand: wanted[1] = true; break;
                    case StoveNeed.BuildWater:
                    case StoveNeed.Water: wanted[2] = true; break;
                    case StoveNeed.Nutrient: _stoveWantsNutrient = true; break;
                }
            }

            if (_stoveSiteSources.Count == 0)
            {
                if (!_stoveSiteIdle)
                {
                    _stoveSiteField.Invalidate();
                    _stoveSiteIdle = true;
                }
            }
            else
            {
                _stoveSiteIdle = false;
                _stoveSiteField ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_stoveSiteField, _stoveSiteSources);
            }

            // A obra da estação tira de qualquer lugar; a areia e a água de cozinhar seguem a lista (depósito antes = não tira dele).
            _stoveFromDepot[1] = buildSand || RouteTakesFromDepot(RouteTarget.KitchenSand);
            _stoveFromDepot[2] = buildWater || RouteTakesFromDepot(RouteTarget.KitchenWater);
            for (int k = 0; k < StoveItemKinds; k++)
                _stoveItemSources[k].Clear();
            if (!_stoveSiteIdle && (wanted[0] || wanted[1] || wanted[2]))
            {
                CollectStoveItems(wanted);
                // A pedra e a areia do monte de fora também servem (pedido do desenvolvedor em 2026-12-12).
                AddPileSources(StoveItemIndex, wanted, _stoveItemSources);
            }
            for (int k = 0; k < StoveItemKinds; k++)
            {
                List<int> sources = _stoveItemSources[k];
                if (!wanted[k] || _stoveSiteIdle || sources.Count == 0)
                {
                    if (!_stoveItemIdle[k])
                    {
                        _stoveItemFields[k].Invalidate();
                        _stoveItemIdle[k] = true;
                    }
                    continue;
                }
                _stoveItemIdle[k] = false;
                _stoveItemFields[k] ??= new FlowField(_grid.Width, _grid.Height, _fieldScratch);
                UpdateField(_stoveItemFields[k], sources);
                sources.Clear();
            }
        }

        /// <summary>Pedras, areias e águas guardadas ou soltas que servem a cada pedido (fora dos cochos e da conversão).</summary>
        void CollectStoveItems(bool[] wanted)
        {
            RectInt area = _grid.Active;
            int cxMin = area.xMin >> PixelGrid.ChunkShift, cxMax = (area.xMax - 1) >> PixelGrid.ChunkShift;
            int cyMin = area.yMin >> PixelGrid.ChunkShift, cyMax = (area.yMax - 1) >> PixelGrid.ChunkShift;
            for (int cy = cyMin; cy <= cyMax; cy++)
            for (int cx = cxMin; cx <= cxMax; cx++)
            {
                if (_grid.GetChunkStoredCount(cx, cy) == 0)
                    continue;
                int x0 = Mathf.Max(area.xMin, cx << PixelGrid.ChunkShift), x1 = Mathf.Min(area.xMax, (cx + 1) << PixelGrid.ChunkShift);
                int y0 = Mathf.Max(area.yMin, cy << PixelGrid.ChunkShift), y1 = Mathf.Min(area.yMax, (cy + 1) << PixelGrid.ChunkShift);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    byte item = _grid.GetStored(x, y);
                    if (item == StoredItems.None)
                        continue;
                    int k = StoveItemIndex(item);
                    if (k >= 0 && wanted[k] && TakesFarmItem(item, x, y) && StoveTakesFrom(k, item, x, y))
                        _stoveItemSources[k].Add(_grid.ToIndex(x, y));
                }
            }
        }

        /// <summary>A areia ou a água da célula serve ao campo <paramref name="k"/>: fora do depósito do tipo, ou dele se o campo pode.</summary>
        bool StoveTakesFrom(int k, byte item, int x, int y) =>
            k == 0 || _stoveFromDepot[k] || _grid.GetStorageRoom(x, y) != StoredItems.KindOf(item);

        /// <summary>Campo do item (0 pedra, 1 areia, 2 água); -1 = não serve à estação.</summary>
        static int StoveItemIndex(byte item)
        {
            if (item == StoredItems.Water)
                return 2;
            if (item == StoredItems.Sand)
                return 1;
            return StoredItems.MaterialOf(item) == CellMaterial.Rock ? 0 : -1;
        }

        FlowField StoveItemField(byte item)
        {
            int k = StoveItemIndex(item);
            return k < 0 || _stoveItemIdle[k] ? null : _stoveItemFields[k];
        }

        /// <summary>Item que a estação pede agora (<see cref="StoveNutrient"/> para o nutriente; None = cozinhar ou nada).</summary>
        static byte StoveItemOf(StoveNeed need)
        {
            switch (need)
            {
                case StoveNeed.BuildStone: return StoredItems.Of(CellMaterial.Rock);
                case StoveNeed.BuildSand:
                case StoveNeed.Sand: return StoredItems.Sand;
                case StoveNeed.BuildWater:
                case StoveNeed.Water: return StoredItems.Water;
                case StoveNeed.Nutrient: return StoveNutrient;
                default: return StoredItems.None;
            }
        }

        /// <summary>Campo até o que a estação pede: o dos nutrientes da cozinha ou o do item.</summary>
        FlowField StoveSourceField(byte item) =>
            item == StoveNutrient ? (_stoveNutrientIdle ? null : _stoveNutrientField) : StoveItemField(item);

        // ---------------------------------------------------------------- contas do passo

        void ResetStoveCounts()
        {
            foreach (Stove s in _stoves)
            {
                s.Claimant = null;
                s.Cook = null;
                s.Locked = false;
            }
        }

        void CountStove(Ant ant)
        {
            CountStoveGroup(ant);
            bool cooking = ant.State == AntState.Cooking;
            if (!cooking && ant.State != AntState.TendingStove && !(ant.State == AntState.TakingStored && ant.StoreUse == StoreUse.Stove))
                return;
            if (!_grid.InBounds(ant.TargetX, ant.TargetY) || !_stoveAt.TryGetValue(_grid.ToIndex(ant.TargetX, ant.TargetY), out Stove s))
                return;
            if (!cooking)
            {
                // A estação no grupo de uma cozinheira continua dela (a comum que ia a ela desiste ao chegar).
                if (!s.Locked)
                    s.Claimant = ant;
                return;
            }
            // Duas formigas na mesma estação (escolhida no mesmo passo): a segunda procura outro trabalho.
            if (s.Cook == null)
            {
                s.Cook = ant;
            }
            else
            {
                ant.Interacting = false;
                ant.State = AntState.Idle;
            }
        }

        /// <summary>
        /// O grupo de estações da cozinheira (<see cref="Ant.StoveGroup"/>) fica reservado para ela enquanto ela o carrega:
        /// ociosa entre uma viagem e outra, buscando ou levando o item. Fazendo outra coisa (sino, ataque, comer, trabalho de
        /// comum), solta o grupo.
        /// </summary>
        void CountStoveGroup(Ant ant)
        {
            List<Stove> group = ant.StoveGroup;
            if (group.Count == 0)
                return;
            bool keeps = ant.Role == AntRole.Cook && (ant.State == AntState.Idle || ant.State == AntState.TendingStove ||
                ant.State == AntState.TakingStored && ant.StoreUse == StoreUse.Stove);
            if (!keeps)
            {
                group.Clear();
                return;
            }
            for (int i = group.Count - 1; i >= 0; i--)
            {
                Stove s = group[i];
                if (!_stoves.Contains(s) || !s.Built)
                {
                    group.RemoveAt(i);
                    continue;
                }
                s.Claimant = ant;
                s.Locked = true;
            }
        }

        /// <summary>A formiga busca ou leva material para uma estação ainda em obra (conta na seção Cozinha).</summary>
        bool IsStoveBuildTrip(Ant ant) =>
            _grid.InBounds(ant.TargetX, ant.TargetY) && _stoveAt.TryGetValue(_grid.ToIndex(ant.TargetX, ant.TargetY), out Stove s) &&
            !s.Built;

        // ---------------------------------------------------------------- trabalho

        /// <summary>
        /// Trabalho da cozinheira: cozinhar numa estação carregada, carregar e construir (<see cref="TryStartStoveWork"/>). Sem
        /// nada disso, ela faz o trabalho da comum.
        /// </summary>
        bool TryCookWork(Ant ant) =>
            TryContinueStoveGroup(ant) || TryStartCooking(ant) || TryStartStoveWork(ant, load: true, build: true);

        /// <summary>Carga da receita (areia, água ou nutriente), o que a cozinheira junta no grupo antes de cozinhar.</summary>
        static bool IsLoadNeed(StoveNeed need) => need == StoveNeed.Sand || need == StoveNeed.Water || need == StoveNeed.Nutrient;

        static int StoveDistance(Stove a, Stove b) => Mathf.Max(Mathf.Abs(a.MouthX - b.MouthX), Mathf.Abs(a.MouthY - b.MouthY));

        /// <summary>
        /// Reserva para a cozinheira a estação <paramref name="first"/> e até <see cref="CookExtraStoves"/> outras prontas que
        /// pedem carga, todas a até <see cref="CookReach"/> células umas das outras (assim, mexendo qualquer uma, as outras
        /// cozinham junto). Pedido do desenvolvedor em 2026-12-07: ela trava as estações que vai usar, carrega todas e só então
        /// começa a cozinhar.
        /// </summary>
        void FormStoveGroup(Ant ant, Stove first)
        {
            ReleaseStoveGroup(ant);
            List<Stove> group = ant.StoveGroup;
            group.Add(first);
            while (group.Count < 1 + CookExtraStoves)
            {
                Stove best = null;
                int bestDistance = int.MaxValue;
                foreach (Stove s in _stoves)
                {
                    if (group.Contains(s) || !s.Built || s.Locked || s.Cook != null || HelpedStove(s) || !IsLoadNeed(s.Need))
                        continue;
                    // Reservada por uma comum que ainda vai buscar o nutriente: a cozinheira passa na frente (StoveFreeFor).
                    if (s.Claimant != null && !(s.Need == StoveNeed.Nutrient && StillFetchingNutrient(s.Claimant)))
                        continue;
                    int far = 0;
                    foreach (Stove g in group)
                        far = Mathf.Max(far, StoveDistance(s, g));
                    if (far > CookReach)
                        continue;
                    int d = StoveDistance(s, first);
                    if (d < bestDistance)
                    {
                        best = s;
                        bestDistance = d;
                    }
                }
                if (best == null)
                    break;
                group.Add(best);
            }
            foreach (Stove s in group)
            {
                s.Claimant = ant;
                s.Locked = true;
            }
        }

        /// <summary>Solta as estações reservadas pela cozinheira.</summary>
        void ReleaseStoveGroup(Ant ant)
        {
            foreach (Stove s in ant.StoveGroup)
            {
                if (s.Claimant != ant)
                    continue;
                s.Claimant = null;
                s.Locked = false;
            }
            ant.StoveGroup.Clear();
        }

        /// <summary>
        /// Segue com o grupo reservado: busca o item que a estação do grupo mais perto pede (e mais um por estação do grupo que
        /// pede o mesmo, até a carga dela). Com o grupo todo carregado, ou o que falta sem item ao alcance agora, solta o grupo e
        /// vai mexer na estação carregada do grupo mais perto: as outras, a até <see cref="CookReach"/>, cozinham junto.
        /// </summary>
        bool TryContinueStoveGroup(Ant ant)
        {
            List<Stove> group = ant.StoveGroup;
            if (group.Count == 0)
                return false;
            if (Recalled || _stoveSiteIdle || _stoveSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable || !SectionAllows(WorkSection.Kitchen, ant))
            {
                ReleaseStoveGroup(ant);
                return false;
            }
            Stove next = null, cookAt = null;
            byte nextItem = StoredItems.None;
            int nextDistance = int.MaxValue, cookDistance = int.MaxValue;
            foreach (Stove s in group)
            {
                if (!_stoves.Contains(s))
                    continue;
                StoveNeed need = s.Need;
                int d = Mathf.Max(Mathf.Abs(s.MouthX - ant.X), Mathf.Abs(s.MouthY - ant.Y));
                if (need == StoveNeed.Cook)
                {
                    if (s.Cook == null && !HelpedStove(s) && d < cookDistance)
                    {
                        cookAt = s;
                        cookDistance = d;
                    }
                    continue;
                }
                if (!IsLoadNeed(need) || !StoveNeedRouted(need))
                    continue;
                byte item = StoveItemOf(need);
                FlowField items = StoveSourceField(item);
                if (items == null || items.Get(ant.X, ant.Y) == FlowField.Unreachable || d >= nextDistance)
                    continue;
                next = s;
                nextItem = item;
                nextDistance = d;
            }
            if (next != null)
            {
                StartStoveTrip(ant, next, nextItem);
                return true;
            }
            ReleaseStoveGroup(ant);
            if (cookAt == null)
                return false;
            StartCooking(ant, cookAt);
            return true;
        }

        /// <summary>Vai cozinhar na estação carregada sem ninguém, a mais perto (<see cref="AntState.Cooking"/>).</summary>
        bool TryStartCooking(Ant ant)
        {
            if (_stoves.Count == 0 || _stoveSiteIdle || Recalled || _stoveSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            // Todo o trabalho do ambiente (obra, carga e operação) segue a seção dele (pedido do desenvolvedor em 2026-12-10).
            if (!SectionAllows(WorkSection.Kitchen, ant))
                return false;
            Stove best = null;
            int bestDistance = int.MaxValue;
            foreach (Stove s in _stoves)
            {
                if (s.Cook != null || s.Claimant != null || s.Need != StoveNeed.Cook || HelpedStove(s))
                    continue;
                int d = Mathf.Max(Mathf.Abs(s.MouthX - ant.X), Mathf.Abs(s.MouthY - ant.Y));
                if (d < bestDistance)
                {
                    best = s;
                    bestDistance = d;
                }
            }
            if (best == null)
                return false;
            StartCooking(ant, best);
            return true;
        }

        void StartCooking(Ant ant, Stove s)
        {
            ReleaseDumpSide(ant);
            s.Cook = ant;
            ant.TargetX = s.MouthX;
            ant.TargetY = s.MouthY;
            ant.StoreTarget = StorageKind.None;
            ant.FarmItem = StoredItems.None;
            ant.Interacting = false;
            ant.State = AntState.Cooking;
            UpdateCooking(ant);
        }

        /// <summary>
        /// Vai até a estação e fica ao lado mexendo (<see cref="Ant.Interacting"/>). Sai se a estação some ou já não pede
        /// cozimento, ou quando o sino toca; o tempo fica parado onde estava.
        /// </summary>
        void UpdateCooking(Ant ant)
        {
            _stoveAt.TryGetValue(_grid.InBounds(ant.TargetX, ant.TargetY) ? _grid.ToIndex(ant.TargetX, ant.TargetY) : -1, out Stove s);
            if (s == null || s.Cook != null && s.Cook != ant || s.Need != StoveNeed.Cook || Recalled)
            {
                LeaveStove(ant);
                return;
            }
            s.Cook = ant;
            if (!NearCell(ant, s.Mouth))
            {
                ant.Interacting = false;
                if (_stoveSiteIdle || _stoveSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                {
                    LeaveStove(ant);
                    return;
                }
                WalkToCell(ant, s.Access, _stoveSiteField);
                return;
            }
            ant.Interacting = true;
            if (s.MouthX != ant.X)
                ant.FacingX = s.MouthX > ant.X ? 1 : -1;
            ant.Cooldown = _settings.CarePauseSeconds;
        }

        void LeaveStove(Ant ant)
        {
            ant.Interacting = false;
            ant.State = AntState.Idle;
            Hold(ant);
        }

        /// <summary>
        /// Pega o pedido de estação sem dona mais perto entre os permitidos: carregar (<paramref name="load"/>) e construir
        /// (<paramref name="build"/>, só com a seção Cozinha liberada). Carregar vem antes da obra.
        /// </summary>
        bool TryStartStoveWork(Ant ant, bool load, bool build)
        {
            if (_stoves.Count == 0 || _stoveSiteIdle || Recalled || _stoveSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
                return false;
            // Todo o trabalho do ambiente (obra, carga e operação) segue a seção dele (pedido do desenvolvedor em 2026-12-10).
            if (!SectionAllows(WorkSection.Kitchen, ant))
                return false;
            Stove best = null;
            byte bestItem = StoredItems.None;
            int bestScore = int.MaxValue;
            foreach (Stove s in _stoves)
            {
                if (s.Claimant != null || s.Locked || s.Cook != null)
                    continue;
                StoveNeed need = s.Need;
                if (need == StoveNeed.None || need == StoveNeed.Cook || (s.Built ? !load : !build) || !StoveNeedRouted(need))
                    continue;
                byte item = StoveItemOf(need);
                FlowField items = StoveSourceField(item);
                if (items == null || items.Get(ant.X, ant.Y) == FlowField.Unreachable)
                    continue;
                int score = (s.Built ? 0 : 1) * 100000 + Mathf.Max(Mathf.Abs(s.MouthX - ant.X), Mathf.Abs(s.MouthY - ant.Y));
                if (score < bestScore)
                {
                    best = s;
                    bestItem = item;
                    bestScore = score;
                }
            }
            if (best == null)
                return false;
            // A cozinheira trava as estações perto que vai carregar junto (pedido do desenvolvedor em 2026-12-07).
            if (ant.Role == AntRole.Cook && best.Built)
                FormStoveGroup(ant, best);
            StartStoveTrip(ant, best, bestItem);
            return true;
        }

        /// <summary>Reserva a estação e sai atrás do item dela (o nutriente pelo campo da cozinha; o resto, guardado ou solto).</summary>
        void StartStoveTrip(Ant ant, Stove best, byte bestItem)
        {
            ReleaseDumpSide(ant);
            best.Claimant = ant;
            ant.TargetX = best.MouthX;
            ant.TargetY = best.MouthY;
            ant.StoreTarget = StorageKind.None;
            ant.FarmItem = bestItem;
            ant.StoveLoad = 0;
            if (bestItem == StoveNutrient)
            {
                // O nutriente não é item da grade: vai buscá-lo pelo campo da cozinha e o leva na boca.
                ant.NutrientLoad = 0;
                ant.RichLoad = 0;
                ant.State = AntState.TendingStove;
                UpdateTendingStove(ant);
                return;
            }
            ant.State = AntState.TakingStored;
            ant.StoreUse = StoreUse.Stove;
            UpdateTaking(ant);
        }

        /// <summary>Alguma estação pede trabalho que a cozinheira pode fazer agora: a emprestada como comum volta ao papel.</summary>
        bool StoveWorkWaiting
        {
            get
            {
                if (_stoveSiteIdle)
                    return false;
                foreach (Stove s in _stoves)
                {
                    if (s.Claimant != null || s.Cook != null)
                        continue;
                    StoveNeed need = s.Need;
                    if (need == StoveNeed.Cook)
                    {
                        if (!HelpedStove(s))
                            return true;
                        continue;
                    }
                    if (need != StoveNeed.None && StoveNeedRouted(need) && StoveSourceField(StoveItemOf(need)) != null)
                        return true;
                }
                return false;
            }
        }

        /// <summary>Alguma estação pronta e livre pede carga que tem de onde vir: a carregadora emprestada como comum volta ao papel.</summary>
        bool StoveLoadWaiting
        {
            get
            {
                if (_stoveSiteIdle)
                    return false;
                foreach (Stove s in _stoves)
                {
                    if (s.Claimant != null || s.Locked || s.Cook != null || !s.Built)
                        continue;
                    StoveNeed need = s.Need;
                    if (IsLoadNeed(need) && StoveNeedRouted(need) && StoveSourceField(StoveItemOf(need)) != null)
                        return true;
                }
                return false;
            }
        }

        /// <summary>Pega o item do pedido (<see cref="TryPickStored"/>): guardado ou solto, fora dos cochos e da conversão.</summary>
        bool TryPickStoveItem(Ant ant, int x, int y, byte item)
        {
            int k = StoveItemIndex(item);
            if (k < 0 || k != StoveItemIndex(ant.FarmItem) || !TakesFarmItem(item, x, y) || !StoveTakesFrom(k, item, x, y))
                return false;
            byte shade = _grid.GetStoredShade(x, y);
            _grid.SetStored(x, y, StoredItems.None);
            Emit(SfxId.Dig, x, y);
            if (x != ant.X)
                ant.FacingX = x > ant.X ? 1 : -1;
            ant.Cooldown = _settings.DropSeconds;
            ant.StoreUse = StoreUse.None;
            ant.FarmItem = item;
            // A água vai na boca, como a da fazendeira; o resto vai na mão.
            if (item != StoredItems.Water)
                ant.PickUp(StoredItems.MaterialOf(item), shade, _grid.ToIndex(x, y));
            ant.ReturningSoil = false;
            ant.State = AntState.TendingStove;
            ant.StoveLoad = 1;
            TakeMoreStoveItems(ant, item);
            return true;
        }

        /// <summary>
        /// A cozinheira e a carregadora pegam mais areias ou águas em volta (até <see cref="TakeMoreReach"/> células), até a
        /// carga de planta delas e só quantas as outras estações pedem: as do grupo, na cozinheira (pedido do desenvolvedor em
        /// 2026-12-07); as livres, na carregadora (<see cref="FreeStovesWanting"/>, pedido do mesmo dia). A areia vai para a
        /// pilha da mão; a água, na boca.
        /// </summary>
        void TakeMoreStoveItems(Ant ant, byte item)
        {
            int wanted = StovesWantingMore(ant, item);
            if (wanted <= 0)
                return;
            int k = StoveItemIndex(item);
            int extra = Mathf.Min(CarryCapacityOf(ant, item) - ant.StoveLoad, wanted);
            for (int i = 0; i < TakeMoreOffsets.Length && extra > 0; i++)
            {
                int x = ant.X + TakeMoreOffsets[i].x, y = ant.Y + TakeMoreOffsets[i].y;
                if (!_grid.InBounds(x, y) || _grid.GetStored(x, y) != item || !TakesFarmItem(item, x, y) || !StoveTakesFrom(k, item, x, y))
                    continue;
                byte shade = _grid.GetStoredShade(x, y);
                _grid.SetStored(x, y, StoredItems.None);
                if (item != StoredItems.Water)
                    ant.PickUp(StoredItems.MaterialOf(item), shade, _grid.ToIndex(x, y));
                ant.StoveLoad++;
                ant.Cooldown += _settings.DropSeconds;
                extra--;
            }
        }

        /// <summary>
        /// Carga por viagem de areia, água ou nutriente para as estações e a área de terra fofa: a cozinheira leva um de cada
        /// por estação que ela trabalha (<see cref="CookStations"/>, pedido do desenvolvedor em 2026-12-09); as outras, nutriente
        /// pela carga de planta, água na boca (<see cref="WaterCapacity"/>) e areia na mão pela carga de escavação.
        /// </summary>
        int CarryCapacityOf(Ant ant, byte item) =>
            ant.Role == AntRole.Cook ? CookStations
            : item == StoveNutrient ? PlantCapacityOf(ant)
            : item == StoredItems.Water ? WaterCapacity(ant) : SoilCapacityOf(ant);

        /// <summary>Estações que a cozinheira trabalha de uma vez: a que ela mexe e as que cozinham junto.</summary>
        const int CookStations = 1 + CookExtraStoves;

        /// <summary>
        /// Quantos itens a mais a formiga leva por viagem às estações: a cozinheira, para o grupo dela; a carregadora (também
        /// emprestada como comum), para as estações livres que pedem o mesmo item. As outras levam um.
        /// </summary>
        int StovesWantingMore(Ant ant, byte item) =>
            ant.Role == AntRole.Cook ? GroupWanting(ant, item) : ant.Role == AntRole.Carrier ? FreeStovesWanting(ant, item) : 0;

        /// <summary>
        /// Estações prontas, sem dona e fora de um grupo travado, que pedem <paramref name="item"/> (fora a que a formiga leva
        /// agora). A reservada por quem ainda vai buscar o nutriente conta como livre (<see cref="StoveFreeFor"/>).
        /// </summary>
        int FreeStovesWanting(Ant ant, byte item)
        {
            int n = 0;
            foreach (Stove s in _stoves)
            {
                if (s.MouthX == ant.TargetX && s.MouthY == ant.TargetY || !s.Built || s.Locked || s.Cook != null)
                    continue;
                if (s.Claimant != null && !(item == StoveNutrient && StillFetchingNutrient(s.Claimant)))
                    continue;
                if (StoveTakes(s, item) && StoveNeedRouted(LoadNeedOf(item)))
                    n++;
            }
            return n;
        }

        /// <summary>Estações do grupo da formiga, fora a que ela leva o item agora, que pedem <paramref name="item"/>.</summary>
        int GroupWanting(Ant ant, byte item)
        {
            int n = 0;
            foreach (Stove s in ant.StoveGroup)
            {
                if (s.MouthX == ant.TargetX && s.MouthY == ant.TargetY || !_stoves.Contains(s))
                    continue;
                if (s.Built && StoveTakes(s, item) && StoveNeedRouted(LoadNeedOf(item)))
                    n++;
            }
            return n;
        }

        /// <summary>
        /// A estação aceita o item agora: na obra, o pedido dela; pronta, qualquer insumo da receita que ainda falte, fora de
        /// ordem (pedido do desenvolvedor em 2026-12-09: com as estações do grupo em fases diferentes, a cozinheira levava só 1
        /// areia e 1 água por viagem).
        /// </summary>
        static bool StoveTakes(Stove s, byte item)
        {
            if (item == StoredItems.None)
                return false;
            if (!s.Built)
                return StoveItemOf(s.Need) == item;
            if (item == StoredItems.Sand)
                return !s.Sand;
            if (item == StoredItems.Water)
                return !s.Water;
            return item == StoveNutrient && !s.Nutrient;
        }

        /// <summary>Pedido de carga da receita para o item (areia, água ou nutriente).</summary>
        static StoveNeed LoadNeedOf(byte item) =>
            item == StoredItems.Sand ? StoveNeed.Sand : item == StoredItems.Water ? StoveNeed.Water : StoveNeed.Nutrient;

        /// <summary>
        /// Leva o item à estação reservada e o põe pela boca. Com <see cref="StoveNutrient"/> e a boca vazia, antes vai buscar
        /// o nutriente pelo campo da cozinha. A estação que já não o quer troca por outra que queira; sem nenhuma, o item segue o
        /// caminho de sempre.
        /// </summary>
        void UpdateTendingStove(Ant ant)
        {
            bool nutrient = ant.FarmItem == StoveNutrient;
            if (nutrient && ant.NutrientLoad <= 0 && !FetchStoveNutrient(ant))
                return;
            _stoveAt.TryGetValue(_grid.InBounds(ant.TargetX, ant.TargetY) ? _grid.ToIndex(ant.TargetX, ant.TargetY) : -1, out Stove s);
            bool valid = s != null && StoveFreeFor(s, ant) && s.Cook == null && StoveTakes(s, ant.FarmItem);
            if (!valid)
            {
                s = NearestStoveWanting(ant);
                if (s == null)
                {
                    PutBackStoveItem(ant);
                    return;
                }
                ant.TargetX = s.MouthX;
                ant.TargetY = s.MouthY;
            }
            s.Claimant = ant;
            if (NearCell(ant, s.Mouth))
            {
                if (s.MouthX != ant.X)
                    ant.FacingX = s.MouthX > ant.X ? 1 : -1;
                ant.Cooldown = _settings.DropSeconds;
                _stoveDirty = true;
                PutIntoStove(s, ant);
                return;
            }
            if (_stoveSiteIdle || _stoveSiteField.Get(ant.X, ant.Y) == FlowField.Unreachable)
            {
                PutBackStoveItem(ant);
                return;
            }
            WalkToCell(ant, s.Access, _stoveSiteField);
        }

        /// <summary>
        /// Ida ao nutriente da estação: desce o campo da cozinha e, chegando, pega um nutriente comum na boca. Devolve true quando
        /// já está com ele (segue para a estação no mesmo passo); false se gastou o passo andando ou desistiu.
        /// </summary>
        bool FetchStoveNutrient(Ant ant)
        {
            FlowField field = _stoveNutrientIdle ? null : _stoveNutrientField;
            int d = field == null ? FlowField.Unreachable : field.Get(ant.X, ant.Y);
            if (d == 0)
            {
                for (int k = -1; k < 8; k++)
                {
                    int x = k < 0 ? ant.X : ant.X + AntNavigation.Dx[k];
                    int y = k < 0 ? ant.Y : ant.Y + AntNavigation.Dy[k];
                    if (!_grid.InBounds(x, y) || !StoveCanTakeNutrient(x, y))
                        continue;
                    _grid.SetNutrient(x, y, false);
                    ant.NutrientLoad = 1;
                    ant.RichLoad = 0;
                    ant.Cooldown = _settings.DropSeconds;
                    TakeMoreStoveNutrients(ant);
                    return true;
                }
            }
            else if (d != FlowField.Unreachable && StepDownhill(ant, field))
            {
                return false;
            }
            // Outra formiga levou o nutriente ou não há caminho: desiste e escolhe de novo.
            ant.FarmItem = StoredItems.None;
            ant.State = AntState.Idle;
            Hold(ant);
            return false;
        }

        /// <summary>
        /// A cozinheira e a carregadora pegam mais nutrientes comuns em volta (até <see cref="TakeMoreReach"/> células, como a
        /// buscadora da rainha), até a carga de planta delas e só quantos as outras estações ainda pedem (<see cref="StovesWantingMore"/>;
        /// pedido do desenvolvedor em 2026-12-07). Cada um a mais custa o tempo de mais uma pegada; ela os entrega um por estação (<see cref="PutIntoStove"/>).
        /// </summary>
        void TakeMoreStoveNutrients(Ant ant)
        {
            int extra = Mathf.Min(CarryCapacityOf(ant, StoveNutrient) - ant.NutrientLoad, StovesWantingMore(ant, StoveNutrient));
            for (int i = 0; i < TakeMoreOffsets.Length && extra > 0; i++)
            {
                int x = ant.X + TakeMoreOffsets[i].x, y = ant.Y + TakeMoreOffsets[i].y;
                if (!_grid.InBounds(x, y) || !StoveCanTakeNutrient(x, y))
                    continue;
                _grid.SetNutrient(x, y, false);
                ant.NutrientLoad++;
                ant.Cooldown += _settings.DropSeconds;
                extra--;
            }
        }

        /// <summary>
        /// A formiga reservou a estação mas ainda vai buscar o nutriente (sai da boca vazia). Quem já tem nutriente na boca pode
        /// passar na frente dela: no Play Mode de 2026-12-07 as comuns, saindo atrás dos mesmos nutrientes, reservavam todas as
        /// estações e a cozinheira nunca levava o segundo. A que chega sem nutriente desiste (<see cref="FetchStoveNutrient"/>), e
        /// a que acha outro troca de estação em <see cref="UpdateTendingStove"/>.
        /// </summary>
        static bool StillFetchingNutrient(Ant claimant) =>
            claimant != null && claimant.State == AntState.TendingStove && claimant.FarmItem == StoveNutrient && claimant.NutrientLoad <= 0;

        /// <summary>
        /// A estação está livre para a formiga: sem dona, dela, ou de quem ainda vai buscar o nutriente que ela já leva (fora do
        /// grupo travado de uma cozinheira).
        /// </summary>
        static bool StoveFreeFor(Stove s, Ant ant) =>
            s.Claimant == null || s.Claimant == ant ||
            !s.Locked && ant.FarmItem == StoveNutrient && ant.NutrientLoad > 0 && StillFetchingNutrient(s.Claimant);

        void PutIntoStove(Stove s, Ant ant)
        {
            byte item = ant.FarmItem;
            bool wasBuilt = s.Built;
            // Pronta, o insumo entra no que ele é, fora de ordem (StoveTakes); na obra, no pedido dela.
            switch (wasBuilt ? LoadNeedOf(item) : s.Need)
            {
                case StoveNeed.BuildStone: s.Stone++; break;
                case StoveNeed.BuildSand: s.BuildSand++; break;
                case StoveNeed.BuildWater: s.BuildWater++; break;
                case StoveNeed.Sand: s.Sand = true; break;
                case StoveNeed.Water: s.Water = true; break;
                case StoveNeed.Nutrient: s.Nutrient = true; break;
            }
            CellMaterial carried = ant.Carried;
            if (item == StoveNutrient)
            {
                ant.NutrientLoad = Mathf.Max(0, ant.NutrientLoad - 1);
                ant.RichLoad = 0;
                // Sobrou nutriente na boca (a cozinheira pegou vários): segue para a próxima estação que pede; sem nenhuma,
                // UpdateTendingStove o larga no chão perto dela.
                if (ant.NutrientLoad > 0)
                {
                    s.Claimant = null;
                    ant.State = AntState.TendingStove;
                    Emit(SfxId.Drop, s.MouthX, s.MouthY);
                    return;
                }
            }
            else
            {
                if (item != StoredItems.Water)
                    ant.DropTop();
                // Sobrou areia ou água (a cozinheira pegou várias para o grupo): segue para a próxima estação que pede.
                if (wasBuilt && ant.StoveLoad > 1)
                {
                    ant.StoveLoad--;
                    ant.State = AntState.TendingStove;
                    Emit(SfxId.Drop, s.MouthX, s.MouthY);
                    return;
                }
                ant.StoveLoad = 0;
            }
            ant.FarmItem = StoredItems.None;
            Emit(wasBuilt ? SfxId.Drop : SfxId.Build, s.MouthX, s.MouthY);
            if (!wasBuilt)
                EmitFx(FxId.Build, s.MouthX, s.MouthY, carried == CellMaterial.Empty ? CellMaterial.Rock : carried);
            if (!wasBuilt && s.Built)
                StovesBuilt++;
            // Sobrou algo na mão (carregadora com carga cheia): segue o caminho de sempre.
            if (ant.CarriedCount > 0)
                StartDelivery(ant);
            else
                ant.State = AntState.Idle;
        }

        /// <summary>Outra estação sem dona que aceita o item, primeiro as do grupo da formiga e depois a mais perto; null = nenhuma.</summary>
        Stove NearestStoveWanting(Ant ant)
        {
            Stove best = null;
            int bestDistance = int.MaxValue;
            foreach (Stove s in _stoves)
            {
                if (!StoveFreeFor(s, ant) || s.Cook != null || !StoveTakes(s, ant.FarmItem))
                    continue;
                int d = (ant.StoveGroup.Contains(s) ? 0 : 100000) + Mathf.Max(Mathf.Abs(s.MouthX - ant.X), Mathf.Abs(s.MouthY - ant.Y));
                if (d < bestDistance)
                {
                    best = s;
                    bestDistance = d;
                }
            }
            return best;
        }

        /// <summary>
        /// Nenhuma estação quer mais o item (pedido do desenvolvedor em 2026-12-07): a areia, a água e o nutriente voltam ao
        /// depósito do tipo, ou ficam no chão perto dela se ele não existe ou encheu (<see cref="ReturnWaterLoad"/>,
        /// <see cref="ReturnNutrientLoad"/>, <see cref="ReturnHeldItem"/>); a pedra da obra segue o caminho de sempre.
        /// </summary>
        void PutBackStoveItem(Ant ant)
        {
            byte item = ant.FarmItem;
            ant.FarmItem = StoredItems.None;
            if (item == StoveNutrient)
            {
                ReturnNutrientLoad(ant);
                return;
            }
            int left = Mathf.Max(1, ant.StoveLoad);
            ant.StoveLoad = 0;
            if (item == StoredItems.Water)
            {
                ReturnWaterLoad(ant, left);
                return;
            }
            if (item == StoredItems.Sand && IsSand(ant.Carried))
            {
                ReturnHeldItem(ant);
                return;
            }
            if (ant.CarriedCount > 0)
            {
                StartDelivery(ant);
                return;
            }
            ant.State = AntState.Idle;
            Hold(ant);
        }

        // ---------------------------------------------------------------- nutriente na boca

        /// <summary>
        /// Sobra de nutriente na boca: volta ao depósito de nutrientes se ele recebe o comum, tem vaga e caminho; senão fica no
        /// chão perto dela. Viagem de guarda comum (<see cref="UpdateNutrientStocking"/>).
        /// </summary>
        void ReturnNutrientLoad(Ant ant)
        {
            const int k = (int)StorageKind.Nutrients;
            int load = Mathf.Max(1, ant.NutrientLoad);
            if (ant.RichLoad <= 0 && _nutrientDepotFeeds && !_storeFieldIdle[k] && _storeFree[k] - _nutrientStockLoad >= load &&
                _putFields[k].Get(ant.X, ant.Y) != FlowField.Unreachable)
            {
                ant.NutrientLoad = load;
                ant.StoreTarget = StorageKind.Nutrients;
                ant.State = AntState.Delivering;
                _nutrientStockLoad += load;
                return;
            }
            DropNutrientLoad(ant);
            ant.State = AntState.Idle;
            Hold(ant);
        }

        /// <summary>Larga no chão, perto da formiga, os nutrientes da boca (os melhores continuam melhores).</summary>
        void DropNutrientLoad(Ant ant)
        {
            for (int n = Mathf.Max(0, ant.NutrientLoad); n > 0; n--)
                DropNutrientNear(ant.X, ant.Y, TakeRichFromLoad(ant));
            ant.NutrientLoad = 0;
            ant.RichLoad = 0;
        }

        /// <summary>Tira um nutriente da conta dos melhores da boca, se houver: devolve true se o nutriente que sai é o melhor.</summary>
        static bool TakeRichFromLoad(Ant ant)
        {
            if (ant.RichLoad <= 0)
                return false;
            ant.RichLoad--;
            return true;
        }

        // ---------------------------------------------------------------- save

        /// <summary>Estação de um save (versão 38): boca, obra entregue e carga (bits: 1 areia, 2 água, 4 nutriente). O relógio não vai.</summary>
        public struct StoveRecord
        {
            public int X, Y;
            public byte Stone, BuildSand, BuildWater, Load;
        }

        public void ExportStoves(List<StoveRecord> records)
        {
            records.Clear();
            foreach (Stove s in _stoves)
                records.Add(s.ToRecord());
        }

        /// <summary>Estações do save. Os lugares são relidos no passo seguinte: a pronta fica enquanto as células forem vão.</summary>
        public void RestoreStoves(IReadOnlyList<StoveRecord> records)
        {
            _stoves.Clear();
            if (records != null)
            {
                foreach (StoveRecord r in records)
                {
                    if (!_grid.InBounds(r.X, r.Y))
                        continue;
                    _stoves.Add(new Stove
                    {
                        MouthX = r.X, MouthY = r.Y, Side = FurnaceSide.Room,
                        Stone = Mathf.Min(r.Stone, Stove.StoneCost), BuildSand = Mathf.Min(r.BuildSand, Stove.SandCost),
                        BuildWater = Mathf.Min(r.BuildWater, Stove.WaterCost),
                        Sand = (r.Load & 1) != 0, Water = (r.Load & 2) != 0, Nutrient = (r.Load & 4) != 0,
                    });
                }
            }
            RebuildStoveCells();
            _stoveMarks = _stoveStructure = -1;
            _stoveDirty = true;
        }
    }
}
