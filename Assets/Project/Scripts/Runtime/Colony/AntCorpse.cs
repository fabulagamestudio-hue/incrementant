namespace Fabula.Incrementant.Colony
{
    /// <summary>
    /// Corpo de uma formiga morta em combate (REQ-141, pedido do desenvolvedor em 2026-12-07). Fica no chão até uma operária
    /// ociosa levá-lo à rainha, que o come e recupera <see cref="Value"/> nutrientes. Vai para o save
    /// (<see cref="AntCorpseRecord"/>).
    /// </summary>
    public sealed class AntCorpse
    {
        /// <summary>Posição, lado e papel (para o desenho). Não anda sozinho: só cai até o chão ou segue quem o leva.</summary>
        public readonly Ant Body = new Ant();
        /// <summary>Nutrientes que a rainha recupera ao comer o corpo.</summary>
        public int Value;
        /// <summary>Formiga que o leva na boca; null = no chão (ou sendo comido).</summary>
        public Ant Carrier;
        /// <summary>Deixado junto da rainha: ela o come em <see cref="EatTimer"/> segundos.</summary>
        public bool Eating;
        public float EatTimer;
        /// <summary>Cama do hospital onde está deitado (REQ-142); null = fora da cama.</summary>
        public Bed Bed;
        /// <summary>Doses de nutriente já recebidas no tratamento (como as mamadas da larva). Ficam com o corpo se ele sair da cama.</summary>
        public byte Doses;
        /// <summary>Segundos de tratamento já feitos (o ritmo da sala já aplicado).</summary>
        public float Treated;

        public AntRole Role => Body.Role;
        public int X => Body.X;
        public int Y => Body.Y;
    }

    /// <summary>
    /// Corpo de formiga no save (versão 47). O que estava na boca de uma formiga volta no chão, onde ela estava. Versão 48
    /// (REQ-142): se está deitado numa cama (na boca dela), as doses e o tempo de tratamento.
    /// </summary>
    public struct AntCorpseRecord
    {
        public int X, Y, FacingX;
        public byte Role;
        public int Value;
        public bool Eating;
        public float EatTimer;
        public bool InBed;
        public byte Doses;
        public float Treated;
    }
}
