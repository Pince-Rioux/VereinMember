using System.ComponentModel.DataAnnotations;

namespace VereinMember.Models;

public enum ProfileFieldVisibility
{
    [Display(Name = "Alle")]
    Everyone,

    [Display(Name = "Meine Teams")]
    MyTeams,

    [Display(Name = "Trainer")]
    Trainers,

    [Display(Name = "Nur ich")]
    OnlyMe
}
