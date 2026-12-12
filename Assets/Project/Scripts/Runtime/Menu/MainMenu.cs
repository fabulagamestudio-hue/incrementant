using Fabula.Incrementant.Texts;
using Fabula.Incrementant.Audio;
using Fabula.Incrementant.Juice;
using System.IO;
using Fabula.Incrementant.Save;
using Fabula.Incrementant.Settings;
using Fabula.Incrementant.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Fabula.Incrementant.Menu
{
    /// <summary>
    /// Menu principal: iniciar colônia nova, continuar a salva, configurações, sobre o jogo e sair. Roda sobre a cena
    /// de vitrine (a colônia trabalhando ao fundo, ver <c>AntFarmGame</c> em modo vitrine). A hierarquia é montada por
    /// <c>Incrementant/Setup/Criar cena MainMenu</c>.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        [SerializeField] GameObject _buttonsPanel;
        [SerializeField] Button _newGame;
        [SerializeField] Button _continue;
        [SerializeField] Button _settingsButton;
        [SerializeField] Button _about;
        [SerializeField] Button _quit;
        [Tooltip("Ícone e texto do Continuar: cadeado e cinza sem save, seta e escuro com save.")]
        [SerializeField] Image _continueIcon;
        [SerializeField] Text _continueLabel;
        [SerializeField] Sprite _continueLockedIcon;
        [SerializeField] Sprite _continueUnlockedIcon;
        [SerializeField] Text _footer;
        [Tooltip("Troca rápida de idioma (canto da tela); o texto mostra o idioma atual.")]
        [SerializeField] Button _language;
        [SerializeField] Text _languageLabel;
        [SerializeField] SettingsScreen _settings;
        [SerializeField] GameObject _aboutPanel;
        [SerializeField] Button _aboutClose;
        [Tooltip("Painel aberto por Iniciar nova colônia: jogar o tutorial (começa do zero) ou pulá-lo (colônia padrão).")]
        [SerializeField] GameObject _tutorialPanel;
        [SerializeField] Button _playTutorial;
        [SerializeField] Button _skipTutorial;
        [SerializeField] Button _tutorialBack;
        [Tooltip("Painel aberto por Iniciar nova colônia, antes do tutorial: Aprendiz (ovo), Fácil (larva), Normal (rainha) ou Difícil (bicho-pau).")]
        [SerializeField] GameObject _difficultyPanel;
        [SerializeField] Button _apprentice;
        [SerializeField] Button _easy;
        [SerializeField] Button _normal;
        [SerializeField] Button _hard;
        [SerializeField] Button _difficultyBack;
        [Tooltip("Botões \"I\" dos cartões (Aprendiz, Fácil, Normal, Difícil), cada um abrindo o painel de diferenças para o Normal no mesmo índice.")]
        [SerializeField] Button[] _difficultyInfo;
        [SerializeField] GameObject[] _difficultyInfoPanels;
        [SerializeField] Button[] _difficultyInfoBack;
        [Tooltip("Cena da partida carregada por Iniciar e Continuar.")]
        [SerializeField] string _gameScene = GameLaunch.GameSceneName;

        static readonly Color EnabledText = new Color(0.23f, 0.13f, 0.07f);
        static readonly Color DisabledText = new Color(0.45f, 0.45f, 0.47f);

        const string NoSaveKey = "menu.nosave";

        bool _valid;
        bool _hasTutorialChoice;
        bool _hasDifficultyChoice;
        bool _hasDifficultyInfo;
        UnityEngine.Events.UnityAction[] _infoOpen;
        GameDifficulty _difficulty;
        bool _hasSave;
        bool _loading;

        void Awake()
        {
            _valid = _buttonsPanel != null && _newGame != null && _continue != null && _settingsButton != null &&
                     _about != null && _quit != null && _footer != null && _continueIcon != null && _continueLabel != null && _settings != null && _aboutPanel != null &&
                     _aboutClose != null && _language != null && _languageLabel != null;
            if (!_valid)
            {
                Debug.LogError($"{name}: MainMenu com referências faltando (rode Incrementant/Setup/Criar cena MainMenu).", this);
                enabled = false;
                return;
            }
            _hasTutorialChoice = _tutorialPanel != null && _playTutorial != null && _skipTutorial != null && _tutorialBack != null;
            if (!_hasTutorialChoice)
                Debug.LogWarning($"{name}: painel do tutorial ausente; Iniciar nova colônia abre direto com o tutorial (rode Incrementant/Setup/Criar cena MainMenu).", this);
            _hasDifficultyChoice = _difficultyPanel != null && _apprentice != null && _easy != null && _normal != null && _hard != null && _difficultyBack != null;
            if (!_hasDifficultyChoice)
                Debug.LogWarning($"{name}: painel de dificuldade ausente; Iniciar nova colônia começa no Normal (rode Incrementant/Setup/Criar cena MainMenu).", this);
            _hasDifficultyInfo = _hasDifficultyChoice && ValidInfo();
            if (_hasDifficultyChoice && !_hasDifficultyInfo)
                Debug.LogWarning($"{name}: painéis de diferença das dificuldades ausentes ou incompletos (rode Incrementant/Setup/Criar cena MainMenu).", this);
            ButtonSfx.AttachAll(transform.root);
            ButtonJuice.AttachAll(transform.root);
        }

        void OnEnable()
        {
            if (!_valid)
                return;
            _newGame.onClick.AddListener(StartNew);
            _continue.onClick.AddListener(ContinueSaved);
            _settingsButton.onClick.AddListener(OpenSettings);
            _about.onClick.AddListener(OpenAbout);
            _aboutClose.onClick.AddListener(CloseAbout);
            _quit.onClick.AddListener(Quit);
            _language.onClick.AddListener(NextLanguage);
            Loc.LanguageChanged += RefreshSave;
            if (_hasTutorialChoice)
            {
                _playTutorial.onClick.AddListener(PlayTutorial);
                _skipTutorial.onClick.AddListener(SkipTutorial);
                _tutorialBack.onClick.AddListener(CloseTutorialChoice);
                _tutorialPanel.SetActive(false);
            }
            if (_hasDifficultyChoice)
            {
                _apprentice.onClick.AddListener(ChooseApprentice);
                _easy.onClick.AddListener(ChooseEasy);
                _normal.onClick.AddListener(ChooseNormal);
                _hard.onClick.AddListener(ChooseHard);
                _difficultyBack.onClick.AddListener(CloseDifficultyChoice);
                _difficultyPanel.SetActive(false);
            }
            if (_hasDifficultyInfo)
            {
                _infoOpen = new UnityEngine.Events.UnityAction[_difficultyInfo.Length];
                for (int i = 0; i < _difficultyInfo.Length; i++)
                {
                    int index = i;
                    _infoOpen[i] = () => OpenDifficultyInfo(index);
                    _difficultyInfo[i].onClick.AddListener(_infoOpen[i]);
                    _difficultyInfoBack[i].onClick.AddListener(CloseDifficultyInfo);
                    _difficultyInfoPanels[i].SetActive(false);
                }
            }
            _settings.gameObject.SetActive(false);
            _aboutPanel.SetActive(false);
            _buttonsPanel.SetActive(true);
            RefreshSave();
        }

        void OnDisable()
        {
            if (!_valid)
                return;
            _newGame.onClick.RemoveListener(StartNew);
            _continue.onClick.RemoveListener(ContinueSaved);
            _settingsButton.onClick.RemoveListener(OpenSettings);
            _about.onClick.RemoveListener(OpenAbout);
            _aboutClose.onClick.RemoveListener(CloseAbout);
            _quit.onClick.RemoveListener(Quit);
            _language.onClick.RemoveListener(NextLanguage);
            Loc.LanguageChanged -= RefreshSave;
            if (_hasTutorialChoice)
            {
                _playTutorial.onClick.RemoveListener(PlayTutorial);
                _skipTutorial.onClick.RemoveListener(SkipTutorial);
                _tutorialBack.onClick.RemoveListener(CloseTutorialChoice);
            }
            if (_hasDifficultyChoice)
            {
                _apprentice.onClick.RemoveListener(ChooseApprentice);
                _easy.onClick.RemoveListener(ChooseEasy);
                _normal.onClick.RemoveListener(ChooseNormal);
                _hard.onClick.RemoveListener(ChooseHard);
                _difficultyBack.onClick.RemoveListener(CloseDifficultyChoice);
            }
            if (_hasDifficultyInfo && _infoOpen != null)
            {
                for (int i = 0; i < _difficultyInfo.Length; i++)
                {
                    _difficultyInfo[i].onClick.RemoveListener(_infoOpen[i]);
                    _difficultyInfoBack[i].onClick.RemoveListener(CloseDifficultyInfo);
                }
                _infoOpen = null;
            }
        }

        /// <summary>Os três vetores do "I" têm o mesmo tamanho e nenhum item vazio.</summary>
        bool ValidInfo()
        {
            if (_difficultyInfo == null || _difficultyInfoPanels == null || _difficultyInfoBack == null || _difficultyInfo.Length == 0 ||
                _difficultyInfoPanels.Length != _difficultyInfo.Length || _difficultyInfoBack.Length != _difficultyInfo.Length)
                return false;
            for (int i = 0; i < _difficultyInfo.Length; i++)
            {
                if (_difficultyInfo[i] == null || _difficultyInfoPanels[i] == null || _difficultyInfoBack[i] == null)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// "I" de um cartão (pedido de 2026-12-11): abre, sobre os cartões, o painel com a diferença daquele modo para o
        /// Normal. Voltar ou ESC fecham só ele; os cartões continuam abertos atrás.
        /// </summary>
        void OpenDifficultyInfo(int index)
        {
            if (_loading)
                return;
            CloseDifficultyInfo();
            _difficultyInfoPanels[index].SetActive(true);
        }

        void CloseDifficultyInfo()
        {
            foreach (GameObject panel in _difficultyInfoPanels)
                panel.SetActive(false);
        }

        bool DifficultyInfoOpen
        {
            get
            {
                if (!_hasDifficultyInfo)
                    return false;
                foreach (GameObject panel in _difficultyInfoPanels)
                {
                    if (panel.activeSelf)
                        return true;
                }
                return false;
            }
        }

        /// <summary>Há algum save (rápido, auto-save ou a cópia anterior do auto-save): Continuar só vale com um deles presente.</summary>
        void RefreshSave()
        {
            try
            {
                _hasSave = SaveStorage.AnySave();
            }
            catch (IOException)
            {
                _hasSave = false;
            }
            _continue.interactable = _hasSave;
            _continueIcon.sprite = _hasSave ? _continueUnlockedIcon : _continueLockedIcon;
            _continueIcon.color = _hasSave ? Color.white : new Color(1f, 1f, 1f, 0.55f);
            _continueLabel.color = _hasSave ? EnabledText : DisabledText;
            _footer.text = _hasSave ? string.Empty : Loc.T(NoSaveKey);
            _languageLabel.text = Loc.NativeName(GameSettings.Current.Language);
        }

        void NextLanguage()
        {
            GameSettings.Current.Language = Loc.Step(GameSettings.Current.Language, 1);
            GameSettings.NotifyChanged();
            GameSettings.Save();
            RefreshSave();
        }

        /// <summary>
        /// Iniciar nova colônia: primeiro a dificuldade, depois a pergunta do tutorial. Sem o painel de dificuldade na cena vale
        /// o Normal; sem o do tutorial, começa com ele.
        /// </summary>
        void StartNew()
        {
            if (_loading)
                return;
            _difficulty = GameDifficulty.Normal;
            _buttonsPanel.SetActive(false);
            if (_hasDifficultyChoice)
                _difficultyPanel.SetActive(true);
            else
                OpenTutorialChoice();
        }

        void ChooseApprentice() => ChooseDifficulty(GameDifficulty.Apprentice);

        void ChooseEasy() => ChooseDifficulty(GameDifficulty.Easy);

        void ChooseNormal() => ChooseDifficulty(GameDifficulty.Normal);

        void ChooseHard() => ChooseDifficulty(GameDifficulty.Hard);

        void ChooseDifficulty(GameDifficulty difficulty)
        {
            if (_loading)
                return;
            _difficulty = difficulty;
            if (_hasDifficultyInfo)
                CloseDifficultyInfo();
            _difficultyPanel.SetActive(false);
            OpenTutorialChoice();
        }

        void OpenTutorialChoice()
        {
            if (!_hasTutorialChoice)
            {
                StartNew(true);
                return;
            }
            _tutorialPanel.SetActive(true);
        }

        void CloseDifficultyChoice()
        {
            if (_hasDifficultyInfo)
                CloseDifficultyInfo();
            _difficultyPanel.SetActive(false);
            _buttonsPanel.SetActive(true);
        }

        bool DifficultyChoiceOpen => _hasDifficultyChoice && _difficultyPanel.activeSelf;

        void PlayTutorial() => StartNew(true);

        void SkipTutorial() => StartNew(false);

        void StartNew(bool tutorial)
        {
            if (_loading)
                return;
            GameLaunch.RequestNew(tutorial, _difficulty);
            Load();
        }

        /// <summary>Voltar da pergunta do tutorial: volta para a escolha de dificuldade (ou para a coluna, sem ela).</summary>
        void CloseTutorialChoice()
        {
            _tutorialPanel.SetActive(false);
            if (_hasDifficultyChoice)
                _difficultyPanel.SetActive(true);
            else
                _buttonsPanel.SetActive(true);
        }

        bool TutorialChoiceOpen => _hasTutorialChoice && _tutorialPanel.activeSelf;

        void ContinueSaved()
        {
            if (_loading || !_hasSave)
                return;
            GameLaunch.RequestContinue();
            Load();
        }

        void Load()
        {
            _loading = true;
            SceneManager.LoadScene(_gameScene);
        }

        void OpenSettings()
        {
            _buttonsPanel.SetActive(false);
            _settings.gameObject.SetActive(true);
        }

        void OpenAbout()
        {
            _buttonsPanel.SetActive(false);
            _aboutPanel.SetActive(true);
        }

        void CloseAbout()
        {
            _aboutPanel.SetActive(false);
            _buttonsPanel.SetActive(true);
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Update()
        {
            // As configurações se fecham sozinhas (VOLTAR ou ESC): a coluna de botões volta.
            if (!_settings.gameObject.activeSelf && !_aboutPanel.activeSelf && !TutorialChoiceOpen && !DifficultyChoiceOpen && !_buttonsPanel.activeSelf)
                _buttonsPanel.SetActive(true);

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame || VersionHistoryScreen.BlocksEscape)
                return;
            if (_settings.gameObject.activeSelf)
                _settings.Close();
            else if (_aboutPanel.activeSelf)
                CloseAbout();
            else if (TutorialChoiceOpen && !_loading)
                CloseTutorialChoice();
            else if (DifficultyInfoOpen && !_loading)
                CloseDifficultyInfo();
            else if (DifficultyChoiceOpen && !_loading)
                CloseDifficultyChoice();
        }
    }
}
