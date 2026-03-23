using Microsoft.AspNetCore.Mvc;
using AuthenticationApp.Data;
using AuthenticationApp.Models;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace AuthenticationApp.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;

        public AuthController(AppDbContext context)
        {
            _context = context;
        }

        // POST: api/auth/register
        [HttpPost("register")]
        public IActionResult Register([FromBody] RegisterRequest request)
        {
            try
            {
                // Validación básica
                if (request == null)
                {
                    return BadRequest(new { message = "Solicitud vacía" });
                }

                if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
                {
                    return BadRequest(new { message = "Usuario y contraseña son requeridos" });
                }

                if (string.IsNullOrWhiteSpace(request.Email))
                {
                    return BadRequest(new { message = "El email es requerido" });
                }

                if (string.IsNullOrWhiteSpace(request.Document))
                {
                    return BadRequest(new { message = "El documento es requerido" });
                }

                if (request.Password != request.ConfirmPassword)
                {
                    return BadRequest(new { message = "Las contraseñas no coinciden" });
                }

                if (request.Password.Length < 6)
                {
                    return BadRequest(new { message = "La contraseña debe tener al menos 6 caracteres" });
                }

                // Validar email
                try
                {
                    var addr = new System.Net.Mail.MailAddress(request.Email);
                }
                catch
                {
                    return BadRequest(new { message = "El email no es válido" });
                }

                // Validar duplicados
                if (_context.Users.Any(u => u.Username == request.Username))
                {
                    return BadRequest(new { message = "El nombre de usuario ya existe" });
                }

                if (_context.Users.Any(u => u.Email == request.Email))
                {
                    return BadRequest(new { message = "El email ya existe" });
                }

                if (_context.Users.Any(u => u.Document == request.Document))
                {
                    return BadRequest(new { message = "El documento ya existe" });
                }

                // Parsear fechas
                DateTime? dateOfBirth = null;
                if (!string.IsNullOrEmpty(request.DateOfBirth) && DateTime.TryParse(request.DateOfBirth, out var dob))
                {
                    dateOfBirth = dob;
                }

                DateTime? contractDate = null;
                if (!string.IsNullOrEmpty(request.ContractDate) && DateTime.TryParse(request.ContractDate, out var cd))
                {
                    contractDate = cd;
                }

                var user = new User
                {
                    Document = request.Document,
                    Username = request.Username,
                    Password = HashPassword(request.Password),
                    Email = request.Email,
                    FullName = request.FullName,
                    CreatedAt = DateTime.Now,
                    IsActive = true,

                    // Información Personal
                    FirstName = request.FirstName,
                    FirstLastName = request.FirstLastName,
                    SecondLastName = request.SecondLastName,
                    DocumentType = request.DocumentType,
                    Gender = request.Gender,
                    Nationality = request.Nationality,
                    DateOfBirth = dateOfBirth,

                    // Contacto
                    SecondaryEmail = request.SecondaryEmail,
                    Phone = request.Phone,
                    SecondaryPhone = request.SecondaryPhone,
                    SecondaryPhoneType = request.SecondaryPhoneType,

                    // Información Laboral
                    Position = request.Position,
                    Department = request.Department,
                    ContractType = request.ContractType,
                    ContractDate = contractDate
                };

                _context.Users.Add(user);
                _context.SaveChanges();

                return Ok(new { 
                    message = "Usuario registrado exitosamente", 
                    userId = user.Id,
                    user = new {
                        id = user.Id,
                        username = user.Username,
                        email = user.Email,
                        fullName = user.FullName
                    }
                });
            }
            catch (DbUpdateException dbEx)
            {
                System.Diagnostics.Debug.WriteLine($"Database Error: {dbEx.Message}");
                System.Diagnostics.Debug.WriteLine($"Inner Exception: {dbEx.InnerException?.Message}");
                return StatusCode(500, new { 
                    message = "Error al guardar en la base de datos", 
                    details = dbEx.InnerException?.Message 
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Register Error: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"Stack Trace: {ex.StackTrace}");
                return StatusCode(500, new { 
                    message = $"Error al registrar: {ex.Message}",
                    details = ex.InnerException?.Message 
                });
            }
        }

        // POST: api/auth/login
        [HttpPost("login")]
        public IActionResult Login([FromBody] LoginRequest request)
        {
            if (string.IsNullOrEmpty(request.Username) || string.IsNullOrEmpty(request.Password))
            {
                return BadRequest(new { message = "Usuario y contraseña son requeridos" });
            }

            try
            {
                var user = _context.Users.FirstOrDefault(u => u.Username == request.Username && u.IsActive);

                if (user == null)
                {
                    return Unauthorized(new { message = "El usuario no existe o está inactivo" });
                }

                // Verificar si la cuenta está bloqueada Y si el bloqueo aún está vigente
                if (user.IsAccountLocked && user.LockedUntil.HasValue)
                {
                    // Si ya pasó el tiempo de bloqueo, desbloquear automáticamente
                    if (DateTime.Now >= user.LockedUntil.Value)
                    {
                        user.IsAccountLocked = false;
                        user.FailedLoginAttempts = 0;
                        user.LockedUntil = null;
                        _context.SaveChanges();
                    }
                    else
                    {
                        // Aún está en período de bloqueo
                        var tiempoRestante = (user.LockedUntil.Value - DateTime.Now).TotalSeconds;
                        return Unauthorized(new { 
                            message = $"Cuenta bloqueada temporalmente. Intenta nuevamente en {Math.Ceiling(tiempoRestante)} segundos.",
                            accountBlocked = true,
                            tiempoRestante = Math.Ceiling(tiempoRestante),
                            bloqueadoTemporalmente = true
                        });
                    }
                }

                // Verificar contraseña
                if (string.IsNullOrEmpty(user.Password) || !VerifyPassword(request.Password, user.Password))
                {
                    // Incrementar contador de intentos fallidos
                    user.FailedLoginAttempts++;

                    // Si llega a 4 intentos, bloquear la cuenta temporalmente
                    if (user.FailedLoginAttempts >= 4)
                    {
                        user.IsAccountLocked = true;
                        user.LockedUntil = DateTime.Now.AddSeconds(30); // 30 segundos para prueba (normalmente sería 15 minutos)
                        _context.SaveChanges();
                        
                        // Enviar email de notificación de bloqueo
                        SendAccountLockedEmail(user);

                        var tiempoBloqueo = (user.LockedUntil.Value - DateTime.Now).TotalSeconds;
                        return Unauthorized(new { 
                            message = $"Cuenta bloqueada temporalmente por seguridad. Intenta nuevamente en {Math.Ceiling(tiempoBloqueo)} segundos.",
                            accountBlocked = true,
                            bloqueadoTemporalmente = true,
                            tiempoRestante = Math.Ceiling(tiempoBloqueo),
                            intentos = user.FailedLoginAttempts
                        });
                    }

                    _context.SaveChanges();

                    int intentosRestantes = 4 - user.FailedLoginAttempts;
                    return Unauthorized(new { 
                        message = $"Contraseña incorrecta. Intentos restantes: {intentosRestantes}",
                        intentos = user.FailedLoginAttempts,
                        intentosRestantes = intentosRestantes
                    });
                }

                // Login exitoso: resetear contador
                user.FailedLoginAttempts = 0;
                user.IsAccountLocked = false;
                user.LockedUntil = null;
                _context.SaveChanges();
                _context.SaveChanges();

                // Guardar en sesión (o usar JWT en producción)
                HttpContext.Session.SetString("UserId", user.Id.ToString());
                HttpContext.Session.SetString("Username", user.Username ?? "");
                HttpContext.Session.SetString("Email", user.Email ?? "");

                return Ok(new
                {
                    message = "Login exitoso",
                    user = new
                    {
                        id = user.Id,
                        username = user.Username,
                        email = user.Email,
                        fullName = user.FullName,
                        document = user.Document
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = $"Error en el servidor: {ex.Message}" });
            }
        }

        // POST: api/auth/logout
        [HttpPost("logout")]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return Ok(new { message = "Sesión cerrada exitosamente" });
        }

        // POST: api/auth/activate-account
        [HttpPost("activate-account")]
        public IActionResult ActivateAccount([FromBody] ActivateAccountRequest request)
        {
            if (string.IsNullOrEmpty(request?.Token) || string.IsNullOrEmpty(request?.Username))
            {
                return BadRequest(new { message = "Token y usuario son requeridos" });
            }

            try
            {
                var user = _context.Users.FirstOrDefault(u => u.Username == request.Username);

                if (user == null)
                {
                    return NotFound(new { message = "Usuario no encontrado" });
                }

                // Verificar si el token es válido
                if (user.ActivationToken != request.Token)
                {
                    return Unauthorized(new { message = "Token de activación inválido" });
                }

                // Verificar si el token ha expirado
                if (user.ActivationTokenExpiresAt.HasValue && DateTime.Now > user.ActivationTokenExpiresAt.Value)
                {
                    return Unauthorized(new { message = "Token de activación expirado" });
                }

                // Activar la cuenta
                user.IsActive = true;
                user.IsEmailVerified = true;
                user.ActivationToken = null;
                user.ActivationTokenExpiresAt = null;
                user.FailedLoginAttempts = 0;
                _context.SaveChanges();

                return Ok(new
                {
                    message = "Cuenta activada exitosamente",
                    user = new
                    {
                        id = user.Id,
                        username = user.Username,
                        email = user.Email,
                        firstName = user.FirstName,
                        fullName = user.FullName
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = $"Error al activar cuenta: {ex.Message}" });
            }
        }

        // GET: api/auth/profile
        [HttpGet("profile")]
        public IActionResult GetProfile()
        {
            var userIdStr = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            {
                return Unauthorized(new { message = "No hay sesión activa" });
            }

            var user = _context.Users.Find(userId);
            if (user == null)
            {
                return NotFound(new { message = "Usuario no encontrado" });
            }

            return Ok(new
            {
                id = user.Id,
                username = user.Username,
                email = user.Email,
                fullName = user.FullName,
                firstName = user.FirstName,
                firstLastName = user.FirstLastName,
                secondLastName = user.SecondLastName,
                documentType = user.DocumentType,
                document = user.Document,
                gender = user.Gender,
                phone = user.Phone,
                secondaryPhone = user.SecondaryPhone,
                secondaryPhoneType = user.SecondaryPhoneType,
                secondaryEmail = user.SecondaryEmail,
                position = user.Position,
                department = user.Department,
                nationality = user.Nationality,
                dateOfBirth = user.DateOfBirth,
                contractType = user.ContractType,
                contractDate = user.ContractDate,
                photoUrl = user.PhotoUrl,
                bio = user.Bio,
                isActive = user.IsActive,
                createdAt = user.CreatedAt
            });
        }

        // PUT: api/auth/profile
        [HttpPut("profile")]
        public IActionResult UpdateProfile([FromBody] UpdateProfileRequest request)
        {
            var userIdStr = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var userId))
            {
                return Unauthorized(new { message = "No hay sesión activa" });
            }

            var user = _context.Users.Find(userId);
            if (user == null)
            {
                return NotFound(new { message = "Usuario no encontrado" });
            }

            try
            {
                // Actualizar campos permitidos
                if (!string.IsNullOrEmpty(request.FirstName))
                    user.FirstName = request.FirstName;
                if (!string.IsNullOrEmpty(request.FirstLastName))
                    user.FirstLastName = request.FirstLastName;
                if (!string.IsNullOrEmpty(request.SecondLastName))
                    user.SecondLastName = request.SecondLastName;
                if (!string.IsNullOrEmpty(request.DocumentType))
                    user.DocumentType = request.DocumentType;
                if (!string.IsNullOrEmpty(request.Gender))
                    user.Gender = request.Gender;
                if (!string.IsNullOrEmpty(request.Phone))
                    user.Phone = request.Phone;
                if (!string.IsNullOrEmpty(request.SecondaryPhone))
                    user.SecondaryPhone = request.SecondaryPhone;
                if (!string.IsNullOrEmpty(request.SecondaryPhoneType))
                    user.SecondaryPhoneType = request.SecondaryPhoneType;
                if (!string.IsNullOrEmpty(request.SecondaryEmail))
                    user.SecondaryEmail = request.SecondaryEmail;
                if (!string.IsNullOrEmpty(request.Position))
                    user.Position = request.Position;
                if (!string.IsNullOrEmpty(request.Department))
                    user.Department = request.Department;
                if (!string.IsNullOrEmpty(request.Nationality))
                    user.Nationality = request.Nationality;
                if (!string.IsNullOrEmpty(request.ContractType))
                    user.ContractType = request.ContractType;
                if (!string.IsNullOrEmpty(request.PhotoUrl))
                    user.PhotoUrl = request.PhotoUrl;
                if (!string.IsNullOrEmpty(request.Bio))
                    user.Bio = request.Bio;
                if (request.DateOfBirth.HasValue)
                    user.DateOfBirth = request.DateOfBirth;
                if (request.ContractDate.HasValue)
                    user.ContractDate = request.ContractDate;

                _context.SaveChanges();

                return Ok(new { message = "Perfil actualizado exitosamente" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = $"Error al actualizar perfil: {ex.Message}" });
            }
        }

        // Métodos auxiliares
        private string HashPassword(string password)
        {
            using (var sha256 = SHA256.Create())
            {
                var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
                return Convert.ToBase64String(hashedBytes);
            }
        }

        private bool VerifyPassword(string password, string hash)
        {
            var hashOfInput = HashPassword(password);
            return hashOfInput == hash;
        }

        private void SendAccountLockedEmail(User user)
        {
            try
            {
                // TODO: Implementar envío real de email (SendGrid, SMTP, etc.)
                // Por ahora es un placeholder que simula el envío
                System.Diagnostics.Debug.WriteLine($"📧 Email enviado a {user.Email}");
                System.Diagnostics.Debug.WriteLine($"Asunto: Cuenta bloqueada por seguridad");
                System.Diagnostics.Debug.WriteLine($"Mensaje: Su cuenta ha sido bloqueada por seguridad después de 4 intentos fallidos de login.");
                System.Diagnostics.Debug.WriteLine($"Por favor, contacte al área de soporte para desbloquearla.");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al enviar email: {ex.Message}");
            }
        }
    }

    // DTOs
    public class LoginRequest
    {
        public string? Username { get; set; }
        public string? Password { get; set; }
    }

    public class RegisterRequest
    {
        public string? Document { get; set; }
        public string? Username { get; set; }
        public string? Password { get; set; }
        public string? ConfirmPassword { get; set; }
        public string? Email { get; set; }
        public string? FullName { get; set; }

        // Información Personal
        public string? FirstName { get; set; }
        public string? FirstLastName { get; set; }
        public string? SecondLastName { get; set; }
        public string? DocumentType { get; set; }
        public string? Gender { get; set; }
        public string? Nationality { get; set; }
        public string? DateOfBirth { get; set; } // Enviado como string desde Angular

        // Contacto
        public string? SecondaryEmail { get; set; }
        public string? Phone { get; set; }
        public string? SecondaryPhone { get; set; }
        public string? SecondaryPhoneType { get; set; }

        // Información Laboral
        public string? Position { get; set; }
        public string? Department { get; set; }
        public string? ContractType { get; set; }
        public string? ContractDate { get; set; } // Enviado como string desde Angular
    }

    public class UpdateProfileRequest
    {
        // Información Personal
        public string? FirstName { get; set; }
        public string? FirstLastName { get; set; }
        public string? SecondLastName { get; set; }
        public string? DocumentType { get; set; }
        public string? Gender { get; set; }
        public string? Nationality { get; set; }
        public DateTime? DateOfBirth { get; set; }
        
        // Contacto
        public string? SecondaryEmail { get; set; }
        public string? Phone { get; set; }
        public string? SecondaryPhone { get; set; }
        public string? SecondaryPhoneType { get; set; }
        
        // Información Laboral
        public string? Position { get; set; }
        public string? Department { get; set; }
        public string? ContractType { get; set; }
        public DateTime? ContractDate { get; set; }
        
        public string? PhotoUrl { get; set; }
        public string? Bio { get; set; }
    }

    public class ActivateAccountRequest
    {
        public string? Username { get; set; }
        public string? Token { get; set; }
    }
}

