namespace SiloWatch.Domain.Entidades;

/// <summary>
/// "Esta pessoa pode ver esta unidade" (RF-35). O utilizador em si vive na Infrastructure
/// (ASP.NET Core Identity): o domínio só precisa de saber o seu Id.
/// </summary>
public class UtilizadorUnidade
{
    private UtilizadorUnidade() { }

    public UtilizadorUnidade(Guid utilizadorId, Guid unidadeId)
    {
        UtilizadorId = utilizadorId;
        UnidadeId = unidadeId;
    }

    public Guid UtilizadorId { get; private set; }
    public Guid UnidadeId { get; private set; }

    /// <summary>O Administrador e o Técnico vêem tudo; os outros perfis precisam de unidades atribuídas.</summary>
    public static bool VeTodasAsUnidades(PerfilUtilizador perfil) =>
        perfil is PerfilUtilizador.Administrador or PerfilUtilizador.Tecnico;
}
