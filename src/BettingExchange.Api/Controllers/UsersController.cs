using BettingExchange.Api.Dal;
using BettingExchange.Api.Models;
using Microsoft.AspNetCore.Mvc;

namespace BettingExchange.Api.Controllers;

[ApiController]
[Route("api/users")]
public class UsersController : ControllerBase
{
    private readonly UserDal _userDal;

    public UsersController(UserDal userDal)
    {
        _userDal = userDal;
    }

    // Liste des comptes de démo (pour le sélecteur d'utilisateur du front)
    [HttpGet]
    public List<User> GetAll()
    {
        return _userDal.GetAll();
    }
}
