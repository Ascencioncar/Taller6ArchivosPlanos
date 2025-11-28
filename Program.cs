using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;

class Program
{
    const string UsersFile = "Users.txt";
    const string PeopleFile = "people.csv";
    const string LogFile = "log.txt";

    static void Main()
    {
        EnsureFilesExist();
        var users = LoadUsers();
        Console.WriteLine("=== Sistema de Gestión de Personas ===");

        // AuthenticateUser puede devolver null si falla o el usuario está bloqueado
        string? currentUser = AuthenticateUser(users);
        if (string.IsNullOrEmpty(currentUser))
        {
            Console.WriteLine("Usuario bloqueado o no autenticado. Saliendo.");
            return;
        }

        Log($"{currentUser ?? "unknown"} inició sesión.");
        var people = LoadPeople();

        bool exit = false;
        while (!exit)
        {
            Console.WriteLine("\nMenu:");
            Console.WriteLine("1. Crear persona");
            Console.WriteLine("2. Editar persona");
            Console.WriteLine("3. Borrar persona");
            Console.WriteLine("4. Listar personas");
            Console.WriteLine("5. Informe por ciudad (subtotales)");
            Console.WriteLine("6. Exportar CSV (guarda people.csv)");
            Console.WriteLine("7. Cerrar sesión y salir");
            Console.Write("Seleccione una opción: ");
            var opt = Console.ReadLine();
            switch (opt)
            {
                case "1":
                    CreatePerson(people, currentUser);
                    SavePeople(people);
                    break;
                case "2":
                    ListPeople(people);
                    EditPerson(people, currentUser);
                    SavePeople(people);
                    break;
                case "3":
                    ListPeople(people);
                    DeletePerson(people, currentUser);
                    SavePeople(people);
                    break;
                case "4":
                    ListPeople(people);
                    break;
                case "5":
                    ShowReportByCity(people);
                    Log($"{currentUser ?? "unknown"} generó informe por ciudad.");
                    break;
                case "6":
                    SavePeople(people);
                    Console.WriteLine($"Archivo {PeopleFile} guardado.");
                    Log($"{currentUser ?? "unknown"} exportó people.csv.");
                    break;
                case "7":
                    Log($"{currentUser ?? "unknown"} cerró sesión.");
                    exit = true;
                    break;
                default:
                    Console.WriteLine("Opción inválida.");
                    break;
            }
        }
    }

    #region Authentication & Users
    static void EnsureFilesExist()
    {
        if (!File.Exists(UsersFile))
        {
            // archivo users con un usuario admin por defecto
            File.WriteAllText(UsersFile, "admin,admin123!,true" + Environment.NewLine);
        }
        if (!File.Exists(PeopleFile))
        {
            File.WriteAllText(PeopleFile, "ID,FirstName,LastName,City,Phone,Balance" + Environment.NewLine);
        }
        if (!File.Exists(LogFile))
        {
            File.WriteAllText(LogFile, "");
        }
    }

    #region Class User
    class User
    {
       
        public string Username = string.Empty;
        public string Password = string.Empty;
        public bool Active;
    }
    #endregion

    static Dictionary<string, User> LoadUsers()
    {
        var dict = new Dictionary<string, User>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadAllLines(UsersFile).Where(l => !string.IsNullOrWhiteSpace(l)))
        {
            var parts = line.Split(',');
            if (parts.Length >= 3)
            {
                var u = new User
                {
                    Username = parts[0],
                    Password = parts[1],
                    Active = parts[2].Trim().ToLower() == "true"
                };
                dict[u.Username] = u;
            }
        }
        return dict;
    }

    static void SaveUsers(Dictionary<string, User> users)
    {
        var lines = users.Values.Select(u => $"{u.Username},{u.Password},{(u.Active ? "true" : "false")}");
        File.WriteAllLines(UsersFile, lines);
    }

    
    static string? AuthenticateUser(Dictionary<string, User> users)
    {
        Console.WriteLine("Iniciar sesión:");
        Console.Write("Usuario: ");
        var userInput = Console.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(userInput) || !users.ContainsKey(userInput))
        {
            Console.WriteLine("Usuario no encontrado.");
            return null;
        }
        var user = users[userInput];
        if (!user.Active)
        {
            Console.WriteLine("Usuario bloqueado. Contacte a un administrador para desbloquear.");
            return null;
        }

        int attempts = 0;
        while (attempts < 3)
        {
            Console.Write("Contraseña: ");
            var pass = ReadPassword();
            if (pass == user.Password)
            {
                Console.WriteLine($"Bienvenido {user.Username}.");
                return user.Username;
            }
            attempts++;
            Log($"Intento fallido de login para usuario '{user.Username}'. Intento {attempts}.");
            Console.WriteLine($"Contraseña incorrecta. Intentos restantes: {3 - attempts}");
            if (attempts >= 3)
            {
                user.Active = false;
                SaveUsers(users);
                Log($"Usuario '{user.Username}' bloqueado por 3 intentos fallidos.");
                Console.WriteLine("Usuario bloqueado por 3 intentos fallidos.");
                return null;
            }
        }
        return null;
    }

    static string ReadPassword()
    {
        var pass = "";
        ConsoleKeyInfo key;
        while ((key = Console.ReadKey(true)).Key != ConsoleKey.Enter)
        {
            if (key.Key == ConsoleKey.Backspace && pass.Length > 0)
            {
                pass = pass.Substring(0, pass.Length - 1);
                Console.Write("\b \b");
            }
            else if (!char.IsControl(key.KeyChar))
            {
                pass += key.KeyChar;
                Console.Write("*");
            }
        }
        Console.WriteLine();
        return pass;
    }
    #endregion

    #region People CRUD and storage
    class Person
    {
        public int ID;
        // inicializamos las cadenas para evitar CS8618
        public string FirstName = string.Empty;
        public string LastName = string.Empty;
        public string City = string.Empty;
        public string Phone = string.Empty;
        public decimal Balance;
    }

    static List<Person> LoadPeople()
    {
        var list = new List<Person>();
        var lines = File.ReadAllLines(PeopleFile);
        foreach (var line in lines.Skip(1).Where(l => !string.IsNullOrWhiteSpace(l)))
        {
            var parts = SplitCsvLine(line).ToArray();
            if (parts.Length >= 6)
            {
                if (int.TryParse(parts[0], out int id) &&
                    decimal.TryParse(parts[5], NumberStyles.Number, CultureInfo.InvariantCulture, out decimal bal))
                {
                    list.Add(new Person
                    {
                        ID = id,
                        FirstName = parts[1],
                        LastName = parts[2],
                        City = parts[3],
                        Phone = parts[4],
                        Balance = bal
                    });
                }
            }
        }
        return list;
    }

    static IEnumerable<string> SplitCsvLine(string line)
    {
        // manejador simple: no soporta comillas complejas; suficiente para el ejercicio
        return line.Split(',');
    }

    #region SavePeople
    static void SavePeople(List<Person> people)
    {
        var lines = new List<string> { "ID,FirstName,LastName,City,Phone,Balance" };
        lines.AddRange(people.Select(p => $"{p.ID},{EscapeCsv(p.FirstName)},{EscapeCsv(p.LastName)},{EscapeCsv(p.City)},{EscapeCsv(p.Phone)},{p.Balance.ToString(CultureInfo.InvariantCulture)}"));
        File.WriteAllLines(PeopleFile, lines);
    }

    #endregion

    #region EscapeCsv
    static string EscapeCsv(string s)
    {
        if (s == null) return "";
        if (s.Contains(",") || s.Contains("\""))
            return $"\"{s.Replace("\"", "\"\"")}\"";
        return s;
    }
    #endregion

    static void CreatePerson(List<Person> people, string? currentUser)
    {
        Console.WriteLine("Crear nueva persona:");
        int id = GetNextId(people);
        Console.WriteLine($"ID asignado: {id} (único y numérico)");

        string firstName;
        do
        {
            Console.Write("Nombres: ");
            firstName = Console.ReadLine()?.Trim() ?? "";
            if (string.IsNullOrEmpty(firstName)) Console.WriteLine("El nombre es obligatorio.");
        } while (string.IsNullOrEmpty(firstName));

        string lastName;
        do
        {
            Console.Write("Apellidos: ");
            lastName = Console.ReadLine()?.Trim() ?? "";
            if (string.IsNullOrEmpty(lastName)) Console.WriteLine("El apellido es obligatorio.");
        } while (string.IsNullOrEmpty(lastName));

        Console.Write("Ciudad: ");
        string city = Console.ReadLine()?.Trim() ?? "";

        string phone;
        do
        {
            Console.Write("Teléfono: ");
            phone = Console.ReadLine()?.Trim() ?? "";
            if (!IsValidPhone(phone)) Console.WriteLine("Teléfono inválido. Debe tener al menos 7 dígitos.");
        } while (!IsValidPhone(phone));

        decimal balance;
        do
        {
            Console.Write("Saldo (balance): ");
            var bStr = Console.ReadLine()?.Trim();
            if (!decimal.TryParse(bStr, NumberStyles.Number, CultureInfo.InvariantCulture, out balance) || balance < 0)
            {
                Console.WriteLine("Saldo inválido. Debe ser un número positivo (por ejemplo 1000.50).");
                balance = -1;
            }
        } while (balance < 0);

        var p = new Person
        {
            ID = id,
            FirstName = firstName,
            LastName = lastName,
            City = city,
            Phone = phone,
            Balance = balance
        };
        people.Add(p);
        Console.WriteLine($"Persona creada. ID = {id}");
        Log($"{currentUser ?? "unknown"} creó persona ID={id}, {firstName} {lastName}, Ciudad={city}, Saldo={balance.ToString(CultureInfo.InvariantCulture)}");
    }

    #region GetNextId
    static int GetNextId(List<Person> people)
    {
        if (people.Count == 0) return 1;
        int max = people.Max(p => p.ID);
        return max + 1;
    }

    #endregion

    static bool IsValidPhone(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return false;
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        return digits.Length >= 7;
    }

    static void ListPeople(List<Person> people)
    {
        if (!people.Any())
        {
            Console.WriteLine("No hay personas registradas.");
            return;
        }
        Console.WriteLine("ID\tNombres\tApellidos\tCiudad\tTeléfono\tSaldo");
        foreach (var p in people.OrderBy(x => x.ID))
        {
            Console.WriteLine($"{p.ID}\t{p.FirstName}\t{p.LastName}\t{p.City}\t{p.Phone}\t{p.Balance.ToString("N2", CultureInfo.InvariantCulture)}");
        }
    }
    #region  EditPerson Funtion
    static void EditPerson(List<Person> people, string? currentUser)
    {
        Console.Write("Ingrese ID de la persona a editar: ");
        if (!int.TryParse(Console.ReadLine(), out int id))
        {
            Console.WriteLine("ID inválido.");
            return;
        }
        var p = people.FirstOrDefault(x => x.ID == id);
        if (p == null)
        {
            Console.WriteLine("Persona no encontrada.");
            return;
        }

        Console.WriteLine($"Editando persona ID={p.ID}. Presione ENTER para mantener el valor actual.");

        Console.Write($"Nombres ({p.FirstName}): ");
        var first = Console.ReadLine();
        if (!string.IsNullOrEmpty(first)) p.FirstName = first.Trim();
        if (string.IsNullOrEmpty(p.FirstName))
        {
            Console.WriteLine("El nombre no puede quedar vacío. Restaurando valor previo.");
        }

        Console.Write($"Apellidos ({p.LastName}): ");
        var last = Console.ReadLine();
        if (!string.IsNullOrEmpty(last)) p.LastName = last.Trim();
        if (string.IsNullOrEmpty(p.LastName))
        {
            Console.WriteLine("El apellido no puede quedar vacío. Restaurando valor previo.");
        }

        Console.Write($"Ciudad ({p.City}): ");
        var city = Console.ReadLine();
        if (!string.IsNullOrEmpty(city)) p.City = city.Trim();

        while (true)
        {
            Console.Write($"Teléfono ({p.Phone}): ");
            var phone = Console.ReadLine();
            if (string.IsNullOrEmpty(phone)) break; // mantener
            if (IsValidPhone(phone))
            {
                p.Phone = phone.Trim();
                break;
            }
            else
            {
                Console.WriteLine("Teléfono inválido. Intente de nuevo o presione ENTER para mantener el anterior.");
            }
        }

        while (true)
        {
            Console.Write($"Saldo ({p.Balance.ToString(CultureInfo.InvariantCulture)}): ");
            var balStr = Console.ReadLine();
            if (string.IsNullOrEmpty(balStr)) break; // mantener
            if (decimal.TryParse(balStr, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal bal) && bal >= 0)
            {
                p.Balance = bal;
                break;
            }
            else
            {
                Console.WriteLine("Saldo inválido. Debe ser número positivo. Intente de nuevo o presione ENTER para mantener el anterior.");
            }
        }

        Console.WriteLine("Persona actualizada.");
        Log($"{currentUser ?? "unknown"} editó persona ID={p.ID}.");
    }
    #endregion

    static void DeletePerson(List<Person> people, string? currentUser)
    {
        Console.Write("Ingrese ID de la persona a borrar: ");
        if (!int.TryParse(Console.ReadLine(), out int id))
        {
            Console.WriteLine("ID inválido.");
            return;
        }
        var p = people.FirstOrDefault(x => x.ID == id);
        if (p == null)
        {
            Console.WriteLine("Persona no encontrada.");
            return;
        }
        Console.WriteLine("Datos de la persona:");
        Console.WriteLine($"ID: {p.ID}");
        Console.WriteLine($"Nombres: {p.FirstName}");
        Console.WriteLine($"Apellidos: {p.LastName}");
        Console.WriteLine($"Ciudad: {p.City}");
        Console.WriteLine($"Teléfono: {p.Phone}");
        Console.WriteLine($"Saldo: {p.Balance.ToString("N2", CultureInfo.InvariantCulture)}");
        Console.Write("Confirma borrado? (S/N): ");
        var conf = Console.ReadLine();
        if (!string.IsNullOrEmpty(conf) && (conf.Equals("S", StringComparison.OrdinalIgnoreCase) || conf.Equals("Y", StringComparison.OrdinalIgnoreCase)))
        {
            people.Remove(p);
            Console.WriteLine("Persona borrada.");
            Log($"{currentUser ?? "unknown"} borró persona ID={p.ID} ({p.FirstName} {p.LastName}).");
        }
        else
        {
            Console.WriteLine("Operación cancelada.");
        }
    }
    #endregion

    #region Report
    static void ShowReportByCity(List<Person> people)
    {
        if (!people.Any())
        {
            Console.WriteLine("No hay datos para generar el informe.");
            return;
        }

        var grouped = people.GroupBy(p => string.IsNullOrWhiteSpace(p.City) ? "(Sin Ciudad)" : p.City)
                            .OrderBy(g => g.Key);

        decimal grandTotal = 0m;
        foreach (var group in grouped)
        {
            Console.WriteLine($"\nCiudad: {group.Key}\n");
            Console.WriteLine("ID\tNombres\tApellidos\tSaldo");
            Console.WriteLine("--\t--------\t--------\t----------");
            decimal subtotal = 0m;
            foreach (var p in group.OrderBy(x => x.ID))
            {
                Console.WriteLine($"{p.ID}\t{p.FirstName}\t{p.LastName}\t{p.Balance.ToString("N2", CultureInfo.InvariantCulture)}");
                subtotal += p.Balance;
            }
            Console.WriteLine("\t\t\t========");
            Console.WriteLine($"Total: {group.Key}\t\t{subtotal.ToString("N2", CultureInfo.InvariantCulture)}");
            grandTotal += subtotal;
        }
        Console.WriteLine("\n\t\t\t========");
        Console.WriteLine($"Total General:\t\t{grandTotal.ToString("N2", CultureInfo.InvariantCulture)}");
    }
    #endregion

    #region Logging
    static void Log(string message)
    {
        try
        {
            var line = $"[{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")}] {message}";
            File.AppendAllLines(LogFile, new[] { line });
        }
        catch
        {
            // no interrumpir la app por fallo en el log
        }
    }
    #endregion
}
