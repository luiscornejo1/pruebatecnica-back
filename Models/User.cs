using System.ComponentModel.DataAnnotations;

namespace AuthenticationApp.Models
{
    public class User
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "El documento es requerido")]
        [StringLength(20)]
        public string? Document { get; set; }

        [Required(ErrorMessage = "El nombre de usuario es requerido")]
        [StringLength(100)]
        public string? Username { get; set; }

        [Required(ErrorMessage = "La contraseña es requerida")]
        [StringLength(255)]
        [DataType(DataType.Password)]
        public string? Password { get; set; }

        [Required(ErrorMessage = "El email es requerido")]
        [EmailAddress(ErrorMessage = "El email no es válido")]
        [StringLength(100)]
        public string? Email { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [StringLength(255)]
        public string? FullName { get; set; }

        public bool IsActive { get; set; } = true;

        // Campos adicionales de perfil
        // Información Personal
        [StringLength(100)]
        public string? FirstName { get; set; }

        [StringLength(100)]
        public string? FirstLastName { get; set; }

        [StringLength(100)]
        public string? SecondLastName { get; set; }

        [StringLength(50)]
        public string? DocumentType { get; set; } // Cédula, Pasaporte, etc.

        [StringLength(50)]
        public string? Gender { get; set; } // Masculino, Femenino

        [StringLength(100)]
        public string? Nationality { get; set; }

        public DateTime? DateOfBirth { get; set; }

        // Contacto
        [StringLength(100)]
        [EmailAddress]
        public string? SecondaryEmail { get; set; }

        [StringLength(20)]
        public string? Phone { get; set; }

        [StringLength(20)]
        public string? SecondaryPhone { get; set; }

        [StringLength(50)]
        public string? SecondaryPhoneType { get; set; } // Casa, Oficina, etc.

        // Información Laboral
        [StringLength(100)]
        public string? Position { get; set; }

        [StringLength(100)]
        public string? Department { get; set; }

        [StringLength(50)]
        public string? ContractType { get; set; } // CAS, Permanente, etc.

        public DateTime? ContractDate { get; set; }

        [StringLength(100)]
        public string? PhotoUrl { get; set; }

        [StringLength(500)]
        public string? Bio { get; set; }

        // Campos para bloqueo de cuenta
        public int FailedLoginAttempts { get; set; } = 0; // Contador de intentos fallidos
        public bool IsAccountLocked { get; set; } = false; // Indica si la cuenta está bloqueada
        public DateTime? LockedUntil { get; set; } // Fecha hasta la que está bloqueada

        // Campos para activación de cuenta
        [StringLength(255)]
        public string? ActivationToken { get; set; } // Token de activación
        public bool IsEmailVerified { get; set; } = false; // Si el email fue verificado
        public DateTime? ActivationTokenExpiresAt { get; set; } // Expiración del token
    }
}
