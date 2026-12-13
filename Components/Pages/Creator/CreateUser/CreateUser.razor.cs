using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Razor.Internal;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using USPSimGame.Data.Entities;
using USPSimGame.Data.Models.LoginDto;



namespace USPSimGame.Components.Pages.Creator.CreateUser
{
  public partial class CreateUser(UserManager<ApplicationUser> userManager, NavigationManager navigationManager)
  {
    private bool _isBusy = false;

    [SupplyParameterFromForm(FormName = "CreateUser")]
    private UserDto? Dto { get; set; }
    private List<string> SubmitMessage { get; set; } = new();
    private readonly UserManager<ApplicationUser> _userManager = userManager;

    private bool LoginBool { get; set; } = false;
    private readonly NavigationManager _navigationManager = navigationManager;

    protected override void OnInitialized()
    {
      Dto ??= new();

    }




    private async Task AddUser()
    {
      if (_isBusy) return;
      Interlocked.Exchange(ref _isBusy, true);


      if (string.IsNullOrEmpty(Dto!.Email) || string.IsNullOrEmpty(Dto.Password) || string.IsNullOrEmpty(Dto.UserName))
      {
        SubmitMessage.Add("Please enter something in the fields");
        return;
      }


      var user = new ApplicationUser { UserName = Dto.UserName, Email = Dto.Email };
      var resu = await _userManager.CreateAsync(user, Dto.Password);

      if (resu.Succeeded)
      {
        SubmitMessage.Add("Account has has been created");
        await _userManager.AddToRoleAsync(user, "Creator");

        LoginBool = true; // Update UI 

        await Task.Delay(500);
        _navigationManager.NavigateTo("/login-user");
      }
      else
      {
        SubmitMessage = resu.Errors.Select(err => err.Description).ToList();
      }

      _isBusy = false;
    }

    // The rest of the program does not need to know about this DTO.
    private class UserDto
    {

      [Required]
      public string UserName { get; set; } = string.Empty;

      [Required]
      public string Password { get; set; } = string.Empty;

      [Required]
      [EmailAddress]
      public string Email { get; set; } = string.Empty;

    }




  }









}