namespace Blindspot
{
    /// <summary>
    /// Escolhas do menu que atravessam o carregamento da cena (estático: sobrevive ao LoadScene).
    /// FreeMode = modo LIVRE: sem ondas de zumbis, tudo liberado (armas, itens sem limite) e zumbis colocados à mão
    /// pelo modo construção (tecla Z). O menu grava a flag ao abrir cada mapa.
    /// </summary>
    public static class GameSession
    {
        public static bool FreeMode;
    }
}
