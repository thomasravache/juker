using Juker.Modules.Venues.Domain;
using Microsoft.AspNetCore.Identity;

namespace Juker.Modules.Venues.Features.SignIn;

/// <summary>
/// A pessoa contra quem se confere a senha de um usuário que não existe, para a resposta demorar o mesmo. O hash dela é
/// feito uma vez por processo, pelo mesmo conferidor: tem sempre o formato e as repetições dos de verdade.
/// </summary>
internal sealed class UnknownStaff
{
    public UnknownStaff(IPasswordHasher<StaffMember> hasher)
    {
        Person = new StaffMember(Guid.Empty, default, string.Empty, string.Empty);
        Person.SetPassword(Guid.Empty, hasher.HashPassword(Person, StaffPassword.Normalize(StaffPassword.Generate())));
    }

    public StaffMember Person { get; }
}
