using SiloWatch.Domain.Comum;

namespace SiloWatch.Domain.Entidades;

public class Cliente
{
    private Cliente() { } // usado pelo EF Core

    public Cliente(string nome, string? nif, string? contacto)
    {
        Id = Guid.NewGuid();
        DefinirNome(nome);
        Nif = string.IsNullOrWhiteSpace(nif) ? null : nif.Trim();
        Contacto = string.IsNullOrWhiteSpace(contacto) ? null : contacto.Trim();
    }

    public Guid Id { get; private set; }
    public string Nome { get; private set; } = string.Empty;
    public string? Nif { get; private set; }
    public string? Contacto { get; private set; }
    public List<Unidade> Unidades { get; private set; } = [];

    public void DefinirNome(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new DomainException("O nome do cliente é obrigatório.");
        if (nome.Trim().Length > 200)
            throw new DomainException("O nome do cliente não pode ter mais de 200 caracteres.");
        Nome = nome.Trim();
    }
}
