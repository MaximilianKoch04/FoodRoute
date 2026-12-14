using Proyecto.Models.DTO;

namespace Proyecto.Repositories.Abstract
{
    public interface IUserAuthService
    {
        Task<Status> LoginAsync(LoginModel login);
        Task LogoutAsync();
    }
}
