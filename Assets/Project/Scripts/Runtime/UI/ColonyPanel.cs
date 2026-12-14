using System;
using System.Text;
using Fabula.Incrementant.AntFarm;
using Fabula.Incrementant.Colony;
using Fabula.Incrementant.Texts;
using Fabula.Incrementant.Upgrades;
using Fabula.Incrementant.World;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Fabula.Incrementant.UI
{
    /// <summary>
    /// Painel da colônia (botão à esquerda do sino), com sete abas: Estatísticas (formigas por papel, seção de trabalho e
    /// lugar, e a produção por segundo), Atributos (os números de agora: chance de render de cada bloco, velocidade, tempo de
    /// trabalho e carga por tipo, nutrientes e crias), Trabalho (ligar, parar e limitar cada seção de <see cref="WorkPolicy.Jobs"/>, por
    /// "-"/"+" ou slider; a ocupação da rainha fica no <see cref="QueenPanel"/> desde o REQ-206) e Depósitos (o
    /// mesmo controle para cada depósito e a sala de resíduos, <see cref="WorkPolicy.Depots"/>) e Escola (pedidos de troca de
    /// classe, em <c>ColonyPanel.School.cs</c>) e Destinos (ordem e destinos ligados de cada recurso, em
    /// <c>ColonyPanel.Routes.cs</c>) e Produção (o que a fundição e a forja produzem, em <c>ColonyPanel.Production.cs</c>). Só lê e muda
    /// <see cref="AntColony"/>; quem abre e fecha é o <see cref="AntFarmHud"/>. A hierarquia é montada por
    /// <c>Incrementant/Setup/Montar HUD da partida</c>.
    /// </summary>
    public sealed partial class ColonyPanel : MonoBehaviour
    {
        [SerializeField] AntFarmGame _game;
        [SerializeField] Button _close;

        [Header("Abas")]
        [SerializeField] Button _statsTab;
        [SerializeField] Image _statsTabImage;
        [SerializeField] Button _settingsTab;
        [SerializeField] Image _settingsTabImage;
        [SerializeField] Button _depotsTab;
        [SerializeField] Image _depotsTabImage;
        [SerializeField] Button _attributesTab;
        [SerializeField] Image _attributesTabImage;
        [SerializeField] GameObject _statsPage;
        [Tooltip("Aba Trabalho (o nome do campo é de quando era a única aba de configurações).")]
        [SerializeField] GameObject _settingsPage;
        [SerializeField] GameObject _depotsPage;
        [SerializeField] GameObject _attributesPage;
        [SerializeField] Sprite _tabActive;
        [SerializeField] Sprite _tabInactive;

        [Header("Estatísticas (uma coluna de texto cada)")]
        [SerializeField] Text _antsColumn;
        [SerializeField] Text _workColumn;
        [SerializeField] Text _placesColumn;

        [Header("Atributos (três colunas de texto)")]
        [SerializeField] Text[] _attributeColumns;

        [Header("Trabalho e Depósitos: uma linha por seção, na ordem de WorkPolicy.All (cada uma na página do seu grupo)")]
        [SerializeField] Button[] _toggles;
        [SerializeField] Image[] _toggleImages;
        [SerializeField] Text[] _sectionLabels;
        [SerializeField] Text[] _sectionNow;
        [SerializeField] Button[] _minus;
        [SerializeField] Button[] _plus;
        [Tooltip("De 0 ao total de formigas; a última posição (total + 1) é \"sem limite\".")]
        [SerializeField] Slider[] _limitSliders;
        [SerializeField] Text[] _limits;
        [Tooltip("Linha de cada seção (índice = valor da seção) e as setas de prioridade dela (REQ-193).")]
        [SerializeField] RectTransform[] _sectionRows;
        [SerializeField] Button[] _moveUp;
        [SerializeField] Button[] _moveDown;
        [Tooltip("TUDO ATIVO da aba Trabalho.")]
        [SerializeField] Button _reset;
        [Tooltip("TUDO ATIVO da aba Depósitos.")]
        [SerializeField] Button _depotsReset;
        [SerializeField] Sprite _toggleOn;
        [SerializeField] Sprite _toggleOff;

        [Header("Botões de escolha (normal e escolhido) das listas")]
        [SerializeField] Sprite _buttonIdle;
        [SerializeField] Sprite _buttonActive;

        const float RefreshSeconds = 0.25f;
        // Largura das colunas em letras (a fonte é monoespaçada: 16 px por letra).
        const int LabelWidth = 21;
        const int ValueWidth = 6;

        static readonly Color Ink = new Color(0.23f, 0.13f, 0.07f);
        static readonly Color InkOff = new Color(0.36f, 0.33f, 0.30f);
        static readonly Color InkFaint = new Color(0.73f, 0.67f, 0.57f);

        readonly ColonyCensus _census = new ColonyCensus();
        readonly StringBuilder _text = new StringBuilder(512);
        UnityAction[] _toggleHandlers, _minusHandlers, _plusHandlers, _upHandlers, _downHandlers;
        UnityAction<float>[] _sliderHandlers;
        bool _valid;
        // RefreshSections mexe na faixa dos sliders, e mudar maxValue dispara onValueChanged: ignorar enquanto sincroniza.
        bool _syncingSliders;
        Page _page;
        float _nextRefresh;
        // Versão do WorkPolicy da última arrumação das linhas pela prioridade (-1 = arrumar na próxima atualização).
        int _orderedVersion = -1;

        enum Page { Stats, Work, Depots, Attributes, School, Routes, Production }

        /// <summary>Blocos com linha de aproveitamento (<see cref="UpgradeCatalog.BlockLineOf"/>), um por linha, na ordem da árvore.</summary>
        static readonly CellMaterial[] YieldBlocks =
        {
            CellMaterial.Dirt, CellMaterial.Spoil, CellMaterial.Grass, CellMaterial.Sand, CellMaterial.Compost, CellMaterial.Litter,
            CellMaterial.Rock, CellMaterial.CopperOre, CellMaterial.IronOre, CellMaterial.GoldOre,
        };

        public const int AttributeColumnCount = 3;

        /// <summary>Topo da primeira linha das abas Trabalho e Depósitos e o passo entre linhas; o setup do HUD usa as mesmas medidas.</summary>
        public const float SectionRowTop = 36f, SectionRowStep = 56f;

        int Sections => WorkPolicy.Count;

        /// <summary>Altura de cada opção das listas (botão de 42 px e folga) e a margem em volta; o setup do HUD usa as mesmas medidas.</summary>
        public const float QueenOptionStep = 46f, QueenOptionHeight = 42f, QueenListPadding = 8f;

        void Awake()
        {
            int n = Sections;
            _valid = _game != null && _close != null && _statsTab != null && _settingsTab != null && _depotsTab != null &&
                     _statsTabImage != null && _settingsTabImage != null && _depotsTabImage != null && _statsPage != null &&
                     _settingsPage != null && _depotsPage != null && _antsColumn != null && _workColumn != null &&
                     _placesColumn != null && _attributesTab != null && _attributesTabImage != null && _attributesPage != null &&
                     Has(_attributeColumns, AttributeColumnCount) && _reset != null && _depotsReset != null &&
                     Has(_toggles, n) && Has(_toggleImages, n) && Has(_sectionLabels, n) && Has(_sectionNow, n) &&
                     Has(_minus, n) && Has(_plus, n) && Has(_limitSliders, n) && Has(_limits, n) && Has(_sectionRows, n) &&
                     Has(_moveUp, n) && Has(_moveDown, n) && SchoolValid() && RoutesValid() && ProductionValid();
            if (!_valid)
            {
                Debug.LogError($"{name}: ColonyPanel com referências faltando (rode Incrementant/Setup/Montar HUD da partida).", this);
                enabled = false;
                return;
            }
            _toggleHandlers = new UnityAction[n];
            _minusHandlers = new UnityAction[n];
            _plusHandlers = new UnityAction[n];
            _sliderHandlers = new UnityAction<float>[n];
            for (int i = 0; i < n; i++)
            {
                WorkSection section = WorkPolicy.All[i];
                _toggleHandlers[i] = () => Toggle(section);
                _minusHandlers[i] = () => StepLimit(section, -1);
                _plusHandlers[i] = () => StepLimit(section, +1);
                _sliderHandlers[i] = value => SlideLimit(section, value);
            }
            _upHandlers = new UnityAction[n];
            _downHandlers = new UnityAction[n];
            for (int i = 0; i < n; i++)
            {
                WorkSection section = WorkPolicy.All[i];
                _upHandlers[i] = () => Move(section, -1);
                _downHandlers[i] = () => Move(section, +1);
            }
            InitSchool();
            InitRoutes();
            InitProduction();
        }

        static bool Has<T>(T[] array, int length) where T : class
        {
            if (array == null || array.Length != length)
                return false;
            foreach (T item in array)
            {
                if (item == null)
                    return false;
            }
            return true;
        }

        void OnEnable()
        {
            if (!_valid)
                return;
            _close.onClick.AddListener(Close);
            _statsTab.onClick.AddListener(ShowStats);
            _settingsTab.onClick.AddListener(ShowWork);
            _depotsTab.onClick.AddListener(ShowDepots);
            _attributesTab.onClick.AddListener(ShowAttributes);
            _reset.onClick.AddListener(ResetJobs);
            _depotsReset.onClick.AddListener(ResetDepots);
            for (int i = 0; i < Sections; i++)
            {
                _toggles[i].onClick.AddListener(_toggleHandlers[i]);
                _minus[i].onClick.AddListener(_minusHandlers[i]);
                _plus[i].onClick.AddListener(_plusHandlers[i]);
                _limitSliders[i].onValueChanged.AddListener(_sliderHandlers[i]);
                _moveUp[i].onClick.AddListener(_upHandlers[i]);
                _moveDown[i].onClick.AddListener(_downHandlers[i]);
            }
            _orderedVersion = -1;
            BindSchool(true);
            BindRoutes(true);
            BindProduction(true);
            ShowPage(_page);
        }

        void OnDisable()
        {
            if (!_valid)
                return;
            _close.onClick.RemoveListener(Close);
            _statsTab.onClick.RemoveListener(ShowStats);
            _settingsTab.onClick.RemoveListener(ShowWork);
            _depotsTab.onClick.RemoveListener(ShowDepots);
            _attributesTab.onClick.RemoveListener(ShowAttributes);
            _reset.onClick.RemoveListener(ResetJobs);
            _depotsReset.onClick.RemoveListener(ResetDepots);
            for (int i = 0; i < Sections; i++)
            {
                _toggles[i].onClick.RemoveListener(_toggleHandlers[i]);
                _minus[i].onClick.RemoveListener(_minusHandlers[i]);
                _plus[i].onClick.RemoveListener(_plusHandlers[i]);
                _limitSliders[i].onValueChanged.RemoveListener(_sliderHandlers[i]);
                _moveUp[i].onClick.RemoveListener(_upHandlers[i]);
                _moveDown[i].onClick.RemoveListener(_downHandlers[i]);
            }
            BindSchool(false);
            BindRoutes(false);
            BindProduction(false);
        }

        /// <summary>Dicas dos controles das abas Trabalho e Depósitos (o <see cref="HudTooltips"/> é do HUD).</summary>
        public void AttachTooltips(HudTooltips tooltips)
        {
            if (!_valid)
                return;
            for (int i = 0; i < Sections; i++)
            {
                WorkSection section = WorkPolicy.All[i];
                tooltips.Attach(_toggles[i], () => Loc.T(SectionTipKey(section)) + "\n" + Loc.T("tip.colony.toggle"));
                tooltips.Attach(_plus[i], () => Loc.T("tip.colony.plus"));
                tooltips.Attach(_limitSliders[i], () => Loc.T("tip.colony.slider"));
                tooltips.Attach(_moveUp[i], () => Loc.T("tip.colony.up"));
                tooltips.Attach(_moveDown[i], () => Loc.T("tip.colony.down"));
            }
            tooltips.Attach(_reset, () => Loc.T("tip.colony.reset"));
            tooltips.Attach(_depotsReset, () => Loc.T("tip.colony.reset"));
            AttachSchoolTooltips(tooltips);
            AttachRouteTooltips(tooltips);
            AttachProductionTooltips(tooltips);
        }

        public void Close() => gameObject.SetActive(false);

        /// <summary>Botão de aviso da página (PINTAR, RAINHA...): o <see cref="AntFarmHud"/> executa (REQ-206, etapa 6).</summary>
        public event System.Action<AlertAction, PaintRoom> ActionRequested;

        /// <summary>Abre a página que resolve a ação de um aviso (Trabalho, Depósitos, Destinos ou Produção).</summary>
        public void ShowTab(AlertAction action)
        {
            switch (action)
            {
                case AlertAction.Work: ShowPage(Page.Work); break;
                case AlertAction.Depots: ShowPage(Page.Depots); break;
                case AlertAction.Routes: ShowPage(Page.Routes); break;
                case AlertAction.Production: ShowPage(Page.Production); break;
            }
        }

        /// <summary>Aba Trabalho, para o tutorial guiado (REQ-182).</summary>
        public RectTransform WorkTabRect => (RectTransform)_settingsTab.transform;

        /// <summary>Seta de subir da segunda linha da aba Trabalho, na ordem de agora (destaque do tutorial; pedido de 2026-12-14).</summary>
        public RectTransform SecondJobUpRect
        {
            get
            {
                foreach (WorkSection section in WorkPolicy.Jobs)
                {
                    RectTransform row = _sectionRows[(int)section];
                    if (row != null && row.GetSiblingIndex() == 1)
                        return (RectTransform)_moveUp[(int)section].transform;
                }
                return null;
            }
        }

        void ShowStats() => ShowPage(Page.Stats);

        void ShowWork() => ShowPage(Page.Work);

        void ShowDepots() => ShowPage(Page.Depots);

        void ShowAttributes() => ShowPage(Page.Attributes);

        void ShowSchool() => ShowPage(Page.School);

        void ShowPage(Page page)
        {
            CloseSchoolRoleList();
            _page = page;
            _statsPage.SetActive(page == Page.Stats);
            _settingsPage.SetActive(page == Page.Work);
            _depotsPage.SetActive(page == Page.Depots);
            _attributesPage.SetActive(page == Page.Attributes);
            _schoolPage.SetActive(page == Page.School);
            _routesPage.SetActive(page == Page.Routes);
            _productionPage.SetActive(page == Page.Production);
            if (_tabActive != null && _tabInactive != null)
            {
                _statsTabImage.sprite = page == Page.Stats ? _tabActive : _tabInactive;
                _settingsTabImage.sprite = page == Page.Work ? _tabActive : _tabInactive;
                _depotsTabImage.sprite = page == Page.Depots ? _tabActive : _tabInactive;
                _attributesTabImage.sprite = page == Page.Attributes ? _tabActive : _tabInactive;
                _schoolTabImage.sprite = page == Page.School ? _tabActive : _tabInactive;
                _routesTabImage.sprite = page == Page.Routes ? _tabActive : _tabInactive;
                _productionTabImage.sprite = page == Page.Production ? _tabActive : _tabInactive;
            }
            _nextRefresh = 0f;
        }

        void Toggle(WorkSection section)
        {
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            colony.Work.SetEnabled(section, !colony.Work.IsEnabled(section));
            _nextRefresh = 0f;
        }

        /// <summary>
        /// Sem limite, o primeiro "-" fixa o limite em quem já está na seção (os cliques seguintes tiram uma por vez); o "+"
        /// passando do total de formigas volta a "sem limite".
        /// </summary>
        void StepLimit(WorkSection section, int step)
        {
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            int limit = colony.Work.LimitOf(section);
            int total = colony.Ants.Count;
            if (limit == WorkPolicy.Unlimited)
            {
                if (step > 0)
                    return;
                limit = Mathf.Min(colony.WorkersIn(section), Mathf.Max(0, total - 1));
            }
            else
            {
                limit += step;
                if (limit < 0)
                    limit = 0;
                else if (step > 0 && limit > total)
                    limit = WorkPolicy.Unlimited;
            }
            colony.Work.SetLimit(section, limit);
            _nextRefresh = 0f;
        }

        /// <summary>Mesma escala do "-"/"+": de 0 ao total de formigas é o limite; o fim do trilho (total + 1) é "sem limite".</summary>
        void SlideLimit(WorkSection section, float value)
        {
            AntColony colony = _game.Colony;
            if (_syncingSliders || colony == null)
                return;
            int limit = Mathf.RoundToInt(value);
            colony.Work.SetLimit(section, limit > colony.Ants.Count ? WorkPolicy.Unlimited : Mathf.Max(0, limit));
            _nextRefresh = 0f;
        }

        /// <summary>Setas da linha: sobe ou desce a seção na prioridade da aba (REQ-193).</summary>
        void Move(WorkSection section, int delta)
        {
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            colony.Work.Move(section, delta);
            _nextRefresh = 0f;
        }

        void ResetJobs() => ResetSections(WorkPolicy.Jobs);

        void ResetDepots() => ResetSections(WorkPolicy.Depots);

        /// <summary>TUDO ATIVO de cada aba: só as seções dela.</summary>
        void ResetSections(WorkSection[] sections)
        {
            AntColony colony = _game.Colony;
            if (colony == null)
                return;
            colony.Work.Reset(sections);
            _nextRefresh = 0f;
        }

        void Update()
        {
            AntColony colony = _game.Colony;
            if (colony == null || Time.unscaledTime < _nextRefresh)
                return;
            _nextRefresh = Time.unscaledTime + RefreshSeconds;
            colony.TakeCensus(_census);
            RefreshProductionAlerts(colony);
            if (_orderedVersion != colony.Work.Version)
            {
                _orderedVersion = colony.Work.Version;
                OrderRows(colony.Work.JobOrder);
                OrderRows(colony.Work.DepotOrder);
            }
            if (_page == Page.Work)
                RefreshSections(colony, WorkPolicy.Jobs);
            else if (_page == Page.Depots)
                RefreshSections(colony, WorkPolicy.Depots);
            else if (_page == Page.Attributes)
                RefreshAttributes(colony);
            else if (_page == Page.School)
                RefreshSchool(colony);
            else if (_page == Page.Routes)
                RefreshRoutes(colony);
            else if (_page == Page.Production)
                RefreshProduction(colony);
            else
                RefreshStats(colony);
        }

        // ---------------------------------------------------------------- estatísticas

        /// <summary>
        /// Só exceções (REQ-206): contagens zeradas somem, as listas vêm da maior para a menor e um bloco sem nenhuma linha
        /// some com o título. "Sem trabalho" fica vermelho quando passa de metade das adultas.
        /// </summary>
        void RefreshStats(AntColony colony)
        {
            _text.Clear();
            Title(Loc.T("colony.stats.ants"));
            Line(Loc.T("colony.stats.adults"), $"{colony.Ants.Count}/{colony.AdultCapacity}");
            CountLine(Loc.T("colony.stats.brood"), colony.Brood.Count);
            CountLine(Loc.T("colony.stats.idle"), _census.Idle, _census.Idle * 2 > colony.Ants.Count ? Tone.Bad : Tone.Plain);
            CountLine(Loc.T("colony.stats.fighting"), _census.Fighting);
            CountLine(Loc.T("colony.stats.depots"), DepotWorkers());
            foreach (AntRole role in AntRoles.All)
                AddCount(Loc.T(AntFarmHud.RoleKey(role)), _census.Roles[(int)role]);
            CountBlock(Loc.T("colony.stats.roles"));
            _antsColumn.text = _text.ToString();

            _text.Clear();
            foreach (WorkSection section in WorkPolicy.Jobs)
            {
                if (colony.Work.IsEnabled(section))
                    AddCount(Loc.T(SectionKey(section)), _census.Sections[(int)section]);
            }
            CountBlock(Loc.T("colony.stats.work"));
            Title(Loc.T("colony.stats.queen"));
            _text.Append(QueenJobStats(colony.QueenJob)).Append('\n');
            Muted(Loc.T(PlaceKey(colony.QueenPlace)));
            if (colony.Recalled)
                _text.Append('\n').Append(Loc.T("colony.stats.recalled")).Append('\n');
            _workColumn.text = _text.ToString();

            _text.Clear();
            foreach (ColonyPlace place in Places)
                AddCount(Loc.T(PlaceKey(place)), _census.Places[(int)place]);
            CountBlock(Loc.T("colony.stats.places"));
            bool rateTitle = false;
            RateLine(colony, ref rateTitle, "colony.rate.toqueen", ColonyRates.Counter.NutrientsToQueen);
            RateLine(colony, ref rateTitle, "colony.rate.grown", ColonyRates.Counter.NutrientsGrown);
            RateLine(colony, ref rateTitle, "colony.rate.harvest", ColonyRates.Counter.PlantsHarvested);
            RateLine(colony, ref rateTitle, "colony.rate.soil", ColonyRates.Counter.SoilDumped);
            _placesColumn.text = _text.ToString();
        }

        readonly System.Collections.Generic.List<(string label, int count)> _counts = new System.Collections.Generic.List<(string, int)>(32);

        void AddCount(string label, int count)
        {
            if (count > 0)
                _counts.Add((label, count));
        }

        /// <summary>Título e as contagens juntadas por <see cref="AddCount"/>, da maior para a menor; nada se a lista ficou vazia.</summary>
        void CountBlock(string title)
        {
            if (_counts.Count > 0)
            {
                _counts.Sort((a, b) => b.count.CompareTo(a.count));
                Title(title);
                foreach ((string label, int count) in _counts)
                    Line(label, count.ToString());
            }
            _counts.Clear();
        }

        void CountLine(string label, int count, Tone tone = Tone.Plain)
        {
            if (count > 0)
                Line(label, count.ToString(), tone);
        }

        /// <summary>Taxa por segundo; some enquanto arredonda para 0.0, e o título só entra com a primeira taxa.</summary>
        void RateLine(AntColony colony, ref bool titled, string key, ColonyRates.Counter counter)
        {
            string value = Rate(colony, counter);
            if (value == "0.0")
                return;
            if (!titled)
                Title(Loc.T("colony.stats.rates"));
            titled = true;
            Line(Loc.T(key), value);
        }

        // ---------------------------------------------------------------- atributos

        /// <summary>
        /// Números de agora, já com a cena, a árvore da rainha e as galerias: o que a simulação usa. Só o que difere da base
        /// aparece (REQ-206). Multiplicadores saem como diferença da base com sinal (+27%), em verde quando melhoram e em
        /// vermelho quando pioram, inclusive nos tempos; chances saem absolutas (15%).
        /// </summary>
        void RefreshAttributes(AntColony colony)
        {
            UpgradeEffects fx = colony.Effects;

            _text.Clear();
            BeginBlock(Loc.T("colony.attr.yield"));
            float baseYield = 1f - colony.BaseEmptyBreakChance;
            foreach (CellMaterial block in YieldBlocks)
            {
                bool breakable = block != CellMaterial.Rock || colony.CanBreakRock(AntRole.Digger) || colony.CanBreakRock(AntRole.Worker);
                if (breakable)
                    Chance(Loc.T(BlockKey(block)), 1f - colony.EmptyBreakChance(block), baseYield);
            }
            BeginBlock(Loc.T("colony.attr.nutrients"));
            float delivery = fx.PlantYield * fx.DeliveryValue;
            if (!Mathf.Approximately(delivery, 1f))
                BlockLine(Loc.T("colony.attr.delivery"), Number(delivery), Tone.Plain);
            BlockLine(Loc.T("colony.attr.bedyield"), colony.BedNutrientYield.ToString(), Tone.Plain);
            Factor(Loc.T("colony.attr.bedtime"), fx.BedTime, lowerIsBetter: true);
            Chance(Loc.T("colony.attr.keepplant"), fx.BedKeepPlantChance, 0f);
            Chance(Loc.T("colony.attr.dewdouble"), fx.DewDoubleChance, 0f);
            if (colony.FarmUnlocked)
                Chance(Loc.T("colony.attr.milkmushroom"), colony.MilkMushroomChance, 0f);
            Factor(Loc.T("colony.attr.storage"), fx.StorageCapacityFactor, lowerIsBetter: false);
            _attributeColumns[0].text = _text.ToString();

            _text.Clear();
            BeginBlock(Loc.T("colony.attr.speed"));
            foreach (AntRole role in AntRoles.All)
            {
                if (Shows(colony, role))
                    AddFactor(Loc.T(AntFarmHud.RoleKey(role)), colony.RoleSpeedFactor(role));
            }
            FactorBlock(lowerIsBetter: false);
            BeginBlock(Loc.T("colony.attr.worktime"));
            Factor(Loc.T("colony.attr.worker.block"), colony.RoleWorkTimeFactor(AntRole.Worker, CellMaterial.Dirt), lowerIsBetter: true);
            Factor(Loc.T("colony.attr.worker.leaf"), colony.RoleWorkTimeFactor(AntRole.Worker, CellMaterial.PlantLeaf), lowerIsBetter: true);
            if (Shows(colony, AntRole.Cutter))
                Factor(Loc.T("colony.attr.cutter.leaf"), colony.RoleWorkTimeFactor(AntRole.Cutter, CellMaterial.PlantLeaf), lowerIsBetter: true);
            if (Shows(colony, AntRole.Digger))
                Factor(Loc.T("colony.attr.digger.block"), colony.RoleWorkTimeFactor(AntRole.Digger, CellMaterial.Dirt), lowerIsBetter: true);
            _attributeColumns[1].text = _text.ToString();

            _text.Clear();
            BeginBlock(Loc.T("colony.attr.load"));
            BlockLine(Loc.T(AntFarmHud.RoleKey(AntRole.Worker)), Load(colony.WorkerPlantLoad, colony.WorkerWaterLoad, colony.WorkerSoilLoad), Tone.Plain);
            if (Shows(colony, AntRole.Carrier))
                BlockLine(Loc.T(AntFarmHud.RoleKey(AntRole.Carrier)), Load(colony.CarrierPlantLoad, colony.CarrierWaterLoad, colony.CarrierSoilLoad), Tone.Plain);
            if (Shows(colony, AntRole.Digger))
                BlockLine(Loc.T(AntFarmHud.RoleKey(AntRole.Digger)), "-/-/" + colony.DiggerSoilLoad, Tone.Plain);
            if (Shows(colony, AntRole.Midden))
                BlockLine(Loc.T(AntFarmHud.RoleKey(AntRole.Midden)), Load(colony.MiddenPlantLoad, colony.MiddenWaterLoad, colony.MiddenSoilLoad), Tone.Plain);
            BeginBlock(Loc.T("colony.attr.brood"));
            Factor(Loc.T("colony.attr.laytime"), colony.Tree.LayIntervalFactor * fx.LayTime, lowerIsBetter: true);
            Factor(Loc.T("colony.attr.larvatime"), fx.LarvaTime, lowerIsBetter: true);
            Factor(Loc.T("colony.attr.pupatime"), fx.PupaTime, lowerIsBetter: true);
            Factor(Loc.T("colony.attr.eggcost"), fx.BroodCostFactor, lowerIsBetter: true);
            Chance(Loc.T("colony.attr.extraegg"), fx.ExtraEggChance, 0f);
            Factor(Loc.T("colony.attr.queenhealth"), fx.QueenHealthFactor * fx.GlobalHealthFactor, lowerIsBetter: false);
            // Melhorias globais da rainha (REQ-152): valem para todas as classes.
            BeginBlock(Loc.T("colony.attr.combat"));
            Factor(Loc.T("colony.attr.antdamage"), fx.GlobalDamageFactor, lowerIsBetter: false);
            Factor(Loc.T("colony.attr.anttaken"), fx.GlobalTakenFactor, lowerIsBetter: true);
            Factor(Loc.T("colony.attr.anthealth"), fx.GlobalHealthFactor, lowerIsBetter: false);
            _attributeColumns[2].text = _text.ToString();
        }

        /// <summary>Tipo liberado na árvore ou já presente (a operária sempre).</summary>
        bool Shows(AntColony colony, AntRole role) =>
            role == AntRole.Worker || colony.Tree.IsRoleUnlocked(role) || _census.Roles[(int)role] > 0;

        // Bloco de atributos: o título só entra com a primeira linha que aparece.
        string _blockTitle;

        void BeginBlock(string title) => _blockTitle = title;

        void BlockLine(string label, string value, Tone tone)
        {
            if (_blockTitle != null)
            {
                Title(_blockTitle);
                _blockTitle = null;
            }
            Line(label, value, tone);
        }

        /// <summary>Chance em % absoluto; some quando arredonda para a base.</summary>
        void Chance(string label, float value, float baseValue)
        {
            int percent = Mathf.RoundToInt(value * 100f);
            if (percent != Mathf.RoundToInt(baseValue * 100f))
                BlockLine(label, percent + "%", Tone.Plain);
        }

        /// <summary>Multiplicador (1 = base) como diferença com sinal; some quando arredonda para 0%.</summary>
        void Factor(string label, float factor, bool lowerIsBetter)
        {
            int delta = Mathf.RoundToInt((factor - 1f) * 100f);
            if (delta != 0)
                BlockLine(label, Signed(delta), (delta < 0) == lowerIsBetter ? Tone.Good : Tone.Bad);
        }

        readonly System.Collections.Generic.List<(string label, int delta)> _factors = new System.Collections.Generic.List<(string, int)>(16);

        void AddFactor(string label, float factor)
        {
            int delta = Mathf.RoundToInt((factor - 1f) * 100f);
            if (delta != 0)
                _factors.Add((label, delta));
        }

        /// <summary>Multiplicadores juntados por <see cref="AddFactor"/>, do maior ganho para a maior perda.</summary>
        void FactorBlock(bool lowerIsBetter)
        {
            _factors.Sort((a, b) => lowerIsBetter ? a.delta.CompareTo(b.delta) : b.delta.CompareTo(a.delta));
            foreach ((string label, int delta) in _factors)
                BlockLine(label, Signed(delta), (delta < 0) == lowerIsBetter ? Tone.Good : Tone.Bad);
            _factors.Clear();
        }

        static string Signed(int percent) => (percent > 0 ? "+" : "") + percent + "%";

        static string Number(float value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        static string Load(int plant, int water, int soil) => plant + "/" + water + "/" + soil;

        static string BlockKey(CellMaterial block)
        {
            switch (block)
            {
                case CellMaterial.Dirt: return "colony.block.dirt";
                case CellMaterial.Spoil: return "colony.block.spoil";
                case CellMaterial.Grass: return "colony.block.grass";
                case CellMaterial.Sand: return "colony.block.sand";
                case CellMaterial.Compost: return "colony.block.compost";
                case CellMaterial.Litter: return "colony.block.litter";
                case CellMaterial.Rock: return "colony.block.rock";
                case CellMaterial.CopperOre: return "colony.block.copper";
                case CellMaterial.IronOre: return "colony.block.iron";
                default: return "colony.block.gold";
            }
        }

        /// <summary>Formigas levando algo aos depósitos e à sala de resíduos (o detalhe está na aba Depósitos).</summary>
        int DepotWorkers()
        {
            int n = 0;
            foreach (WorkSection section in WorkPolicy.Depots)
                n += _census.Sections[(int)section];
            return n;
        }

        static readonly ColonyPlace[] Places = (ColonyPlace[])Enum.GetValues(typeof(ColonyPlace));

        static string Rate(AntColony colony, ColonyRates.Counter counter) =>
            colony.Rates.PerSecond(counter).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        // Cores do texto rico (REQ-206): rótulo apagado, valor na tinta do painel, verde = melhor, vermelho = pior.
        const string LabelHex = "#8C7A64", GoodHex = "#3E7A1E", BadHex = "#A83A2A";

        enum Tone { Plain, Good, Bad }

        /// <summary>Título de bloco (em caixa alta), com uma linha em branco antes quando já há texto na coluna.</summary>
        void Title(string title)
        {
            if (_text.Length > 0)
                _text.Append('\n');
            _text.Append(title).Append('\n');
        }

        void Muted(string text) => _text.Append("<color=").Append(LabelHex).Append('>').Append(text).Append("</color>\n");

        /// <summary>Rótulo apagado à esquerda e valor alinhado à direita na mesma linha (fonte monoespaçada; as tags de cor não ocupam largura).</summary>
        void Line(string label, string value, Tone tone = Tone.Plain)
        {
            // Valor mais largo que a coluna ("741/1012") toma letras do rótulo, para a linha não passar da coluna (REQ-206).
            int valueWidth = Mathf.Max(ValueWidth, value.Length + 1);
            int labelWidth = LabelWidth + ValueWidth - valueWidth;
            if (label.Length > labelWidth)
                label = label.Substring(0, labelWidth);
            _text.Append("<color=").Append(LabelHex).Append('>').Append(label.PadRight(labelWidth)).Append("</color>");
            if (tone == Tone.Plain)
                _text.Append(value.PadLeft(valueWidth));
            else
                _text.Append("<color=").Append(tone == Tone.Good ? GoodHex : BadHex).Append('>').Append(value.PadLeft(valueWidth)).Append("</color>");
            _text.Append('\n');
        }

        // ---------------------------------------------------------------- trabalho e depósitos

        /// <summary>Linhas da aba aberta. Depósito ou sala ainda não pintados aparecem apagados, com SEM SALA no lugar da contagem.</summary>
        /// <summary>
        /// Linhas na ordem da prioridade: na rolagem (aba Trabalho), pela ordem dos irmãos no layout; fora dela (Depósitos),
        /// pela posição. A seta da ponta fica desligada.
        /// </summary>
        void OrderRows(WorkSection[] order)
        {
            for (int rank = 0; rank < order.Length; rank++)
            {
                int i = (int)order[rank];
                RectTransform row = _sectionRows[i];
                if (row.parent.GetComponent<LayoutGroup>() != null)
                    row.SetSiblingIndex(rank);
                else
                    row.anchoredPosition = new Vector2(row.anchoredPosition.x, -(SectionRowTop + rank * SectionRowStep));
                _moveUp[i].interactable = rank > 0;
                _moveDown[i].interactable = rank < order.Length - 1;
            }
        }

        void RefreshSections(AntColony colony, WorkSection[] sections)
        {
            WorkPolicy work = colony.Work;
            int total = colony.Ants.Count;
            _syncingSliders = true;
            foreach (WorkSection section in sections)
            {
                int i = (int)section;
                bool on = work.IsEnabled(section);
                bool room = colony.HasSectionRoom(section);
                Color ink = on && room ? Ink : InkOff;
                _toggleImages[i].sprite = on ? _toggleOn : _toggleOff;
                _sectionLabels[i].text = Loc.T(SectionKey(section));
                _sectionLabels[i].color = ink;
                _sectionNow[i].text = !room ? Loc.T("queen.status.noroom") : on ? _census.Sections[i].ToString() : Loc.T("colony.stopped");
                // Zero apagado: o olho vai às seções com gente (REQ-206).
                _sectionNow[i].color = on && room && _census.Sections[i] == 0 ? InkFaint : ink;
                int limit = work.LimitOf(section);
                _limits[i].text = limit == WorkPolicy.Unlimited ? "" : Loc.T("colony.limit.max", limit); // sem limite: a barra cheia já diz
                _limits[i].color = ink;
                Slider slider = _limitSliders[i];
                slider.minValue = 0f;
                slider.maxValue = total + 1;
                slider.SetValueWithoutNotify(limit == WorkPolicy.Unlimited ? total + 1 : Mathf.Min(limit, total));
            }
            _syncingSliders = false;
        }

        // ---------------------------------------------------------------- chaves (switch: o teste de chaves lê os literais)

        public static string SectionKey(WorkSection section)
        {
            switch (section)
            {
                case WorkSection.Dig: return "colony.section.dig";
                case WorkSection.Build: return "colony.section.build";
                case WorkSection.Harvest: return "colony.section.harvest";
                case WorkSection.QueenFeed: return "colony.section.queenfeed";
                case WorkSection.Nursery: return "colony.section.nursery";
                case WorkSection.Garden: return "colony.section.garden";
                case WorkSection.Dew: return "colony.section.dew";
                case WorkSection.Waste: return "colony.section.waste";
                case WorkSection.FoodDepot: return "colony.section.fooddepot";
                case WorkSection.BlockDepot: return "colony.section.blockdepot";
                case WorkSection.WaterDepot: return "colony.section.waterdepot";
                case WorkSection.SandDepot: return "colony.section.sanddepot";
                case WorkSection.MushroomDepot: return "colony.section.mushroomdepot";
                case WorkSection.LitterDepot: return "colony.section.litterdepot";
                case WorkSection.NectarDepot: return "colony.section.nectardepot";
                case WorkSection.OreDepot: return "colony.section.oredepot";
                case WorkSection.NutrientDepot: return "colony.section.nutrientdepot";
                case WorkSection.Furnace: return "colony.section.furnace";
                case WorkSection.Anvil: return "colony.section.anvil";
                case WorkSection.Kitchen: return "colony.section.kitchen";
                case WorkSection.Hospital: return "colony.section.hospital";
                case WorkSection.Fortify: return "colony.section.fortify";
                case WorkSection.Repair: return "colony.section.repair";
                case WorkSection.LeafRoom: return "colony.section.leafroom";
                case WorkSection.SoilRoom: return "colony.section.soilroom";
                case WorkSection.CorpseCare: return "colony.section.corpsecare";
                case WorkSection.PickItems: return "colony.section.pickitems";
                case WorkSection.Farm: return "colony.section.farm";
                default: return "colony.section.wasteroom";
            }
        }

        static string SectionTipKey(WorkSection section)
        {
            switch (section)
            {
                case WorkSection.Dig: return "tip.colony.section.dig";
                case WorkSection.Build: return "tip.colony.section.build";
                case WorkSection.Harvest: return "tip.colony.section.harvest";
                case WorkSection.QueenFeed: return "tip.colony.section.queenfeed";
                case WorkSection.Nursery: return "tip.colony.section.nursery";
                case WorkSection.Garden: return "tip.colony.section.garden";
                case WorkSection.Dew: return "tip.colony.section.dew";
                case WorkSection.Waste: return "tip.colony.section.waste";
                case WorkSection.FoodDepot: return "tip.colony.section.fooddepot";
                case WorkSection.BlockDepot: return "tip.colony.section.blockdepot";
                case WorkSection.WaterDepot: return "tip.colony.section.waterdepot";
                case WorkSection.SandDepot: return "tip.colony.section.sanddepot";
                case WorkSection.MushroomDepot: return "tip.colony.section.mushroomdepot";
                case WorkSection.LitterDepot: return "tip.colony.section.litterdepot";
                case WorkSection.NectarDepot: return "tip.colony.section.nectardepot";
                case WorkSection.OreDepot: return "tip.colony.section.oredepot";
                case WorkSection.NutrientDepot: return "tip.colony.section.nutrientdepot";
                case WorkSection.Furnace: return "tip.colony.section.furnace";
                case WorkSection.Anvil: return "tip.colony.section.anvil";
                case WorkSection.Kitchen: return "tip.colony.section.kitchen";
                case WorkSection.Hospital: return "tip.colony.section.hospital";
                case WorkSection.Fortify: return "tip.colony.section.fortify";
                case WorkSection.Repair: return "tip.colony.section.repair";
                case WorkSection.LeafRoom: return "tip.colony.section.leafroom";
                case WorkSection.SoilRoom: return "tip.colony.section.soilroom";
                case WorkSection.CorpseCare: return "tip.colony.section.corpsecare";
                case WorkSection.PickItems: return "tip.colony.section.pickitems";
                case WorkSection.Farm: return "tip.colony.section.farm";
                default: return "tip.colony.section.wasteroom";
            }
        }

        /// <summary>Altura da lista com <paramref name="options"/> opções.</summary>
        public static float QueenListHeight(int options) =>
            2 * QueenListPadding + Mathf.Max(0, options - 1) * QueenOptionStep + QueenOptionHeight;

        static string QueenJobStats(QueenJob job) =>
            QueenJobs.TryGetRole(job, out AntRole role) ? Loc.T("colony.queen.working", RoleName(role)) : Loc.T("colony.queen.nesting");

        internal static string RoleName(AntRole role) => Loc.T(AntFarmHud.RoleKey(role)).ToLowerInvariant();

        static string PlaceKey(ColonyPlace place)
        {
            switch (place)
            {
                case ColonyPlace.Outdoor: return "colony.place.outdoor";
                case ColonyPlace.QueenRoom: return "colony.place.queenroom";
                case ColonyPlace.Nursery: return "colony.place.nursery";
                case ColonyPlace.NutrientRoom: return "colony.place.nutrientroom";
                case ColonyPlace.DewRoom: return "colony.place.dewroom";
                case ColonyPlace.WasteRoom: return "colony.place.wasteroom";
                case ColonyPlace.FarmRoom: return "colony.place.farmroom";
                case ColonyPlace.School: return "colony.place.school";
                default: return "colony.place.tunnels";
            }
        }
    }
}
