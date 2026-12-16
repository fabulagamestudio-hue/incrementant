namespace Fabula.Incrementant.Menu
{
    /// <summary>
    /// Dificuldade escolhida no Novo jogo, fixa até o fim da colônia (vai no save). Normal é o modo previsto e vale 0, para que
    /// o valor padrão (saves antigos, cena aberta direto no Editor) seja sempre Normal.
    /// </summary>
    public enum GameDifficulty : byte
    {
        Normal = 0,
        Easy = 1,
        Hard = 2,
        /// <summary>Aprendiz (pedido de 2026-12-11): sandbox antes do Fácil, sem ameaças, com produção instantânea e todas as evoluções já compradas.</summary>
        Apprentice = 3,
    }

    /// <summary>
    /// Escalas de cada dificuldade (REQ-185, premissa do desenvolvedor em 2026-12-10). Normal e Aprendiz valem 1 em todas.
    /// Fácil: ameaças 50% mais espaçadas, metade dos cupins, produção 50% mais rápida e conversões rendendo o dobro. Difícil:
    /// ameaças duas vezes mais frequentes, o dobro de cupins e produção 50% mais lenta. Presas (documento 56): ver
    /// <see cref="PreyInterval"/> e <see cref="PreyHealth"/>.
    /// </summary>
    public static class GameDifficultyScales
    {
        /// <summary>Multiplica o intervalo sorteado entre ataques de cupim e entre aparições do bicho-pau.</summary>
        public static float ThreatInterval(this GameDifficulty difficulty) => difficulty switch
        {
            GameDifficulty.Easy => 1.5f,
            GameDifficulty.Hard => 0.5f,
            _ => 1f,
        };

        /// <summary>
        /// Multiplica o intervalo entre as criaturas que dão alimento (lagarta e minhoca, documento 56): vêm mais vezes no Fácil. Não
        /// são ameaças: no Aprendiz valem os tempos do Normal.
        /// </summary>
        public static float PreyInterval(this GameDifficulty difficulty) => difficulty switch
        {
            GameDifficulty.Easy => 2f / 3f,
            GameDifficulty.Hard => 1.5f,
            _ => 1f,
        };

        /// <summary>Multiplica a vida da lagarta (documento 56). A minhoca usa a vida do bicho-pau.</summary>
        public static float PreyHealth(this GameDifficulty difficulty) => difficulty switch
        {
            GameDifficulty.Easy => 0.5f,
            GameDifficulty.Hard => 1.5f,
            _ => 1f,
        };

        /// <summary>Multiplica a fatia de cupins por formiga em cada ataque.</summary>
        public static float TermiteCount(this GameDifficulty difficulty) => difficulty switch
        {
            GameDifficulty.Easy => 0.5f,
            GameDifficulty.Hard => 2f,
            _ => 1f,
        };

        /// <summary>
        /// Multiplica os tempos de produção: nutrientes (folha e canteiro), pulgões (reprodução, gota e ordenha) e crias
        /// (postura, ovo, larva e pupa). 50% mais rápido = tempo / 1,5. No Aprendiz, instantâneo (<see cref="InstantTime"/>).
        /// </summary>
        public static float ProductionTime(this GameDifficulty difficulty) => difficulty switch
        {
            GameDifficulty.Easy => 1f / 1.5f,
            GameDifficulty.Hard => 1.5f,
            GameDifficulty.Apprentice => InstantTime,
            _ => 1f,
        };

        /// <summary>
        /// Multiplica os tempos das oficinas (forno, bigorna, fogão), da gota da sala de orvalho, da escola e do tratamento do
        /// hospital: 50% mais rápido no Fácil
        /// (pedido do desenvolvedor em 2026-12-11, como o resto da produção) e instantâneo no Aprendiz (<see cref="InstantTime"/>).
        /// Normal e Difícil não mudam.
        /// </summary>
        public static float WorkshopTime(this GameDifficulty difficulty) => difficulty switch
        {
            GameDifficulty.Easy => 1f / 1.5f,
            GameDifficulty.Apprentice => InstantTime,
            _ => 1f,
        };

        /// <summary>
        /// Fator de tempo do Aprendiz (pedido do desenvolvedor em 2026-12-11: o que tiver que ser produzido é instantâneo).
        /// Não é zero para as barras de progresso e os ritmos não dividirem por zero: qualquer tempo do jogo vira menos que um
        /// passo da simulação, então o produto sai no passo seguinte ao que a produção começou.
        /// </summary>
        public const float InstantTime = 1e-5f;

        /// <summary>
        /// Produção instantânea do Aprendiz: além dos tempos (<see cref="ProductionTime"/>, <see cref="WorkshopTime"/>), a sala
        /// de folhas, a área de resíduos, os canteiros, o berçário, a escola e o hospital deixam de esperar formiga cuidando
        /// (relato do desenvolvedor em 2026-12-11: a sala de nutrientes e a escola não ficavam instantâneas).
        /// </summary>
        public static bool InstantProduction(this GameDifficulty difficulty) => difficulty == GameDifficulty.Apprentice;

        /// <summary>
        /// Quantos produtos cada conversão rende por produto do Normal: no Fácil, cada 1 de entrada rende 2 (folha e canteiro
        /// em nutriente, cozinha, fundição, forja e ordenha dos pulgões).
        /// </summary>
        public static int ConversionYield(this GameDifficulty difficulty) => difficulty == GameDifficulty.Easy ? 2 : 1;

        /// <summary>Cupins e bicho-pau atacam (todos os modos menos o Aprendiz).</summary>
        public static bool HasThreats(this GameDifficulty difficulty) => difficulty != GameDifficulty.Apprentice;

        /// <summary>
        /// Modo sem restrições (Aprendiz): começa com toda evolução com sistema comprada (galerias com teto no teto, sem teto
        /// no nível 1; pedido de 2026-12-11), com o saldo de nutrientes do Normal, e o que falta abre sem nível do formigueiro,
        /// condição nem pré-requisito.
        /// </summary>
        public static bool Unrestricted(this GameDifficulty difficulty) => difficulty == GameDifficulty.Apprentice;

        /// <summary>
        /// A produção fora de sala pronta corre no corte do REQ-110 (25%). Fácil e Aprendiz não exigem o ambiente pronto
        /// (pedido do desenvolvedor em 2026-12-11).
        /// </summary>
        public static bool RoomRequired(this GameDifficulty difficulty) =>
            difficulty != GameDifficulty.Easy && difficulty != GameDifficulty.Apprentice;

        /// <summary>
        /// Dedo em pincel (REQ-188, pedido do desenvolvedor em 2026-12-11): no Fácil e no Aprendiz o dedo é um pincel do tamanho
        /// do pincel de marcação (Ctrl+scroll) que quebra enquanto o botão segue apertado e arrasta. O que ele quebra depende de
        /// <see cref="FreeFinger"/>.
        /// </summary>
        public static bool FingerBrush(this GameDifficulty difficulty) =>
            difficulty == GameDifficulty.Easy || difficulty == GameDifficulty.Apprentice;

        /// <summary>
        /// Dedo livre (REQ-188): só no Aprendiz o dedo quebra qualquer sólido menos a rocha-mãe, em qualquer lugar, largando o
        /// item do bloco. No Fácil o pincel segue as regras do Normal (bloco escavável encostado no formigueiro; pedido de
        /// 2026-12-11).
        /// </summary>
        public static bool FreeFinger(this GameDifficulty difficulty) => difficulty == GameDifficulty.Apprentice;

        /// <summary>Maior valor válido do enum (o save recusa acima dele).</summary>
        public const GameDifficulty Last = GameDifficulty.Apprentice;
    }
}
