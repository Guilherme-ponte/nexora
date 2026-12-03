using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Nexora.Application.Abstractions;
using Nexora.Domain.Entities;

namespace Nexora.Infrastructure.Security;

/// <summary>
/// Hash de senha com PBKDF2-SHA256, 600 mil iterações (recomendação atual da
/// OWASP) e sal aleatório. Formato gravado: PBKDF2-SHA256$iteracoes$sal$hash (Base64).
/// Como o número de iterações fica gravado, hashes antigos (100 mil) continuam
/// válidos e são refeitos no próximo login (PrecisaAtualizar).
/// </summary>
public class Pbkdf2SenhaHasher : ISenhaHasher
{
    private const string Prefixo = "PBKDF2-SHA256";
    public const int Iteracoes = 600_000;
    private const int TamanhoSal = 16;
    private const int TamanhoHash = 32;

    public string GerarHash(string senha)
    {
        var sal = RandomNumberGenerator.GetBytes(TamanhoSal);
        var hash = Rfc2898DeriveBytes.Pbkdf2(senha, sal, Iteracoes, HashAlgorithmName.SHA256, TamanhoHash);
        return $"{Prefixo}${Iteracoes}${Convert.ToBase64String(sal)}${Convert.ToBase64String(hash)}";
    }

    public bool PrecisaAtualizar(string hashGravado)
    {
        var partes = hashGravado.Split('$');
        return partes.Length != 4 || partes[0] != Prefixo
               || !int.TryParse(partes[1], out var iteracoes) || iteracoes < Iteracoes;
    }

    public bool Verificar(string senha, string hashGravado)
    {
        var partes = hashGravado.Split('$');
        if (partes.Length != 4 || partes[0] != Prefixo || !int.TryParse(partes[1], out var iteracoes))
            return false;

        try
        {
            var sal = Convert.FromBase64String(partes[2]);
            var esperado = Convert.FromBase64String(partes[3]);
            var calculado = Rfc2898DeriveBytes.Pbkdf2(senha, sal, iteracoes, HashAlgorithmName.SHA256, esperado.Length);
            // Comparação em tempo constante (evita ataque de tempo).
            return CryptographicOperations.FixedTimeEquals(calculado, esperado);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

public class JwtOptions
{
    public const string Secao = "Jwt";
    public string Emissor { get; set; } = "nexora-api";
    public string Audiencia { get; set; } = "nexora-clientes";
    /// <summary>Chave de assinatura (mínimo 32 caracteres). Em produção, vem do Key Vault.</summary>
    public string Chave { get; set; } = string.Empty;
    public int ExpiracaoHoras { get; set; } = 8;
}

/// <summary>Gera o token JWT devolvido no login (site e app usam no cabeçalho Authorization).</summary>
public class JwtTokenService : ITokenService
{
    private readonly JwtOptions _opcoes;

    public JwtTokenService(IOptions<JwtOptions> opcoes) => _opcoes = opcoes.Value;

    public (string Token, DateTime ExpiraEm) Gerar(Usuario usuario)
    {
        var expira = DateTime.UtcNow.AddHours(_opcoes.ExpiracaoHoras);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, usuario.Email),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Name, usuario.Nome),
            new Claim(ClaimTypes.Role, usuario.Papel.ToString())
        };

        var chave = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_opcoes.Chave));
        var token = new JwtSecurityToken(
            issuer: _opcoes.Emissor,
            audience: _opcoes.Audiencia,
            claims: claims,
            expires: expira,
            signingCredentials: new SigningCredentials(chave, SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), expira);
    }
}
