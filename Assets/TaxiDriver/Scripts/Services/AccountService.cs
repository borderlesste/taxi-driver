namespace TaxiDriver
{
    /// <summary>
    /// Cuenta opcional. En el MVP el perfil se guarda en el teléfono. Para sincronizar el historial entre dispositivos,
    /// conectar aquí un backend (por ejemplo Supabase Auth + una tabla de intentos) sin cambiar las pantallas.
    /// </summary>
    public static class AccountService
    {
        public static bool SignedIn => App.Settings.registered;

        public static void Register(string name, string email)
        {
            App.Settings.displayName = name;
            App.Settings.email = email;
            App.Settings.registered = true;
            SaveSystem.Save();
        }

        public static void SignOut()
        {
            App.Settings.registered = false;
            App.Settings.email = "";
            SaveSystem.Save();
        }
    }
}
