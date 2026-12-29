using System.ComponentModel.DataAnnotations;

namespace VereinMember.Models;

public enum ProfileFieldVisibility
{
    [Display(Name = "Nur ich")]
    OnlyMe = 0,

    [Display(Name = "Alle")]
    Everyone = 1,

    [Display(Name = "Meine Teams")]
    MyTeams = 2,

    [Display(Name = "Trainer")]
    Trainers = 3
}
