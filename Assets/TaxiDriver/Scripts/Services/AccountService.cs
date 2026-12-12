namespace TaxiDriver
{
    /// <summary>
    /// Cuenta opcional. En el MVP el perfil se guarda en el teléfono. Para sincronizar el historial entre dispositivos,
    /// conectar aquí un backend (por ejemplo Supabase Auth + una tabla de intentos) sin cambiar las pantallas.
    /// </summary>
    public static class AccountService
    {
        public static bool SignedIn => App.Settings.registered;

        public static bool Register(string name, string email)
        {
            if (!TrySetProfile(App.Settings, name, email)) return false;
            SaveSystem.Save();
            return true;
        }

        public static void SignOut()
        {
            ClearProfile(App.Settings);
            SaveSystem.Save();
        }

        // También se usa al leer perfiles v1. La comprobación de formato no autentica al jugador.
        internal static bool TrySetProfile(PlayerData data, string name, string email)
        {
            name = name?.Trim() ?? "";
            email = email?.Trim() ?? "";
            if (name.Length < 2 || name.Length > 80 || email.Length > 254) return false;
            foreach (char c in name)
                if (char.IsControl(c) || c == '<' || c == '>') return false;
            foreach (char c in email)
                if (char.IsControl(c) || char.IsWhiteSpace(c) || c == '<' || c == '>') return false;
            int at = email.IndexOf('@'), dot = email.LastIndexOf('.');
            if (at < 1 || at != email.LastIndexOf('@') || dot <= at + 1 || dot == email.Length - 1 ||
                email[0] == '.' || email[at - 1] == '.' || email[at + 1] == '.' || email.Contains("..")) return false;

            data.displayName = name;
            data.email = email;
            data.registered = true;
            return true;
        }

        internal static void ClearProfile(PlayerData data)
        {
            data.registered = false;
            data.displayName = "";
            data.email = "";
        }
    }
}
