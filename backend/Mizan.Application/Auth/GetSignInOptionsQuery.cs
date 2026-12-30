using MediatR;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Users;

namespace Mizan.Application.Auth;

public record GetSignInOptionsQuery : IRequest<SignInOptions>;

public class GetSignInOptionsQueryHandler : IRequestHandler<GetSignInOptionsQuery, SignInOptions>
{
    private readonly IGoogleSignIn _google;

    public GetSignInOptionsQueryHandler(IGoogleSignIn google) => _google = google;

    public async Task<SignInOptions> Handle(GetSignInOptionsQuery request, CancellationToken cancellationToken) =>
        new(await _google.GetClientIdAsync(cancellationToken));
}
