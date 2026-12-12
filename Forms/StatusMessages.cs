namespace Tptre4.Forms
{
    public static class StatusMessages
    {
        public const string NenhumSelecionado = "Nenhum cenário foi selecionado!";
        public const string NomeExecutavel = "Digite o nome do executável do jogo!";
        public static string NaoEstaExecutando(string nome) => $"{nome} não está em execução!";
        public const string CenarioNaoFunciona = "O cenário não funciona o Teleport! Tente em outro cenário!";
        public const string ErroAbrirAdmin = "Erro ao abrir. Abra a ferramenta no modo administrador!";
        public const string Buscando = "Buscando o cenário na memória...";
        public const string CoordenadasNaoEncontradas = "Coordenadas do cenário não encontradas na memória! Feche e reabra a ferramenta para tentar novamente!";
        public const string InjecaoFalhou = "Injeção falhou!";
        public static string Feito(string label) => $"Feito! Teleport para {label} !";
        public const string NenhumSelecionadoCancelar = "Não é possível cancelar o Teleport já que nenhum cenário foi selecionado!";
        public const string CenarioInvalidoCancelar = "Não é possível cancelar o Teleport já que o cenário não funciona o Teleport!";
        public const string TeleportCancelado = "Teleport cancelado!";
        public const string ErroCancelar = "Erro ao cancelar! Feche e reabra a ferramenta para tentar novamente!";
        public const string EnderecoInvalido = "Endereço inválido!";
    }
}
