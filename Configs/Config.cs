using System.ComponentModel;
using Exiled.API.Features;
using Exiled.API.Interfaces;

namespace ProjectMER.Configs;

public class Config : IConfig
{
    public bool IsEnabled { get; set; }
    public bool Debug { get; set; }

    [Description(
        "Enables FileSystemWatcher in this plugin. What it does is when you manually change values in a currently loaded map file, after saving the file the plugin will automatically reload the map in-game with the new changes so you won't need to do it yourself.")]
    public bool EnableFileSystemWatcher { get; set; } = false;

    public string PluginFilesDir { get; set; } = Path.Combine(Paths.Configs, "MapEditorReborn");

    [Description("Whether the object will be auto selected when spawning it.")]
    public bool AutoSelect { get; set; } = true;

    /// <summary>Быстрая сборка схематика: блоки и их дети ищутся по заранее построенному индексу, а не перебором всего списка на каждый блок.</summary>
    [Description("Разгрузка сервера: быстрая сборка схематиков (поиск блоков по индексу вместо полного перебора на каждый блок — у схематика на 5000 блоков это сотни мс кадра). false — как раньше")]
    public bool FastSchematicBuild { get; set; } = false;

    /// <summary>Пульты на схематиках: группы «ИО:…» переключают каналы «@…» (свет, светящиеся грани, роторы) по E.</summary>
    [Description("Пульты на схематиках: рычаги, вентили и кнопки (группы «ИО:вид:канал») по E включают и выключают свет, лампы и вращение роторов в группах «@канал». false — выключено")]
    public bool InteractiveControls { get; set; } = false;

    /// <summary>Кэш схематиков: папка по имени и разобранный JSON (до 1 МБ) запоминаются; файл перечитывается, если изменились его дата или размер.</summary>
    [Description("Разгрузка сервера: запоминать, в какой папке лежит схематик, и разобранный JSON (файлы до 1 МБ, всего до 64 МБ) — без обхода всех папок SchemsAndMaps и разбора файла на каждый спавн. Изменённый файл (дата или размер) перечитывается сам. false — как раньше")]
    public bool CacheSchematics { get; set; } = false;

    /// <summary>Скрытая сборка: блоки схематика, который разберёт MERO, спавнятся невидимыми и показываются после разбора — без лишней пересылки блоков, которые MERO сразу заменит.</summary>
    [Description("Разгрузка сервера: блоки схематиков, которые оптимизирует MERO, не рассылаются игрокам до разбора — MERO показывает только то, что оставил на сервере (запасной показ — через 2 с). Убирает двойную пересылку каждого блока при спавне. Нужен MERO с сигналом RevealHiddenBlocks. false — как раньше")]
    public bool HiddenBuildForOptimizer { get; set; } = false;

    /// <summary>Схематики, у которых после ручного спавна все тои, кроме корня и частей под аниматором или Rigidbody, становятся статичными.</summary>
    [Description("Разгрузка сервера: имена схематиков, которые плагины спавнят в раунде без MERO, у которых после спавна все блоки, кроме корня, становятся статичными (IsStatic): сервер перестаёт сверять их позицию каждый кадр, а схематик целиком по-прежнему двигается и прикрепляется за корень. Части под аниматором или с Rigidbody не трогаются. Только для схематиков, части которых плагины не двигают по отдельности. Пусто — как раньше")]
    public List<string> FreezeSchematicBlocks { get; set; } = new();

    [Description("\n" +
                 "# ------------------------------Actions on event------------------------------\n" +
                 "# Below is the list of in-game events that you can use to call certain action.\n" +
                 "# ----------------------------------------------------------------------------\n" +
                 "# \n" +
                 "# Map loading/unloading\n" +
                 "# You can use it to load or unload a map on demand. It supports basic pattern matching, loading/unloading multiple maps or loading/unloading a random map from a list. Loading the same map again reloads it. Unloading the already unloaded map won't do anything.\n" +
                 "# \n" +
                 "# - load:CoolMap\n" +
                 "#   Loads a map that is called CoolMap\n" +
                 "# \n" +
                 "# - unload:CoolMap\n" +
                 "#   Unloads a map that is called CoolMap\n" +
                 "# \n" +
                 "# - load:LczMap,HczMap,EzMap\n" +
                 "#   Loads ALL of the maps listed. You can also just load them individualy with multiple loads.\n" +
                 "# \n" +
                 "# - load:VariantA||VariantB||VariantC\n" +
                 "#   Loads ONE of the maps listed, chances are equal, you can increase them by typing same map name multiple times\n" +
                 "# \n" +
                 "# - load:*\n" +
                 "#   Loads all saved maps\n" +
                 "# \n" +
                 "# - unload:*\n" +
                 "#   Loads all loaded maps, including the Untitled one\n" +
                 "# \n" +
                 "# Console command\n" +
                 "# You can use it to run a custom console command. Remote Admin commands must be prefixed with \"/\"\n" +
                 "# \n" +
                 "# - console:buildinfo\n" +
                 "#   Prints a buildinfo of the server\n" +
                 "# \n" +
                 "# - console:/bc 10 MER is cool\n" +
                 "#   Sends a broadcast to all players\n")]
    public List<string> OnWaitingForPlayers { get; set; } = [];

    public List<string> OnRoundStarted { get; set; } = [];
    public List<string> OnLczDecontaminationStarted { get; set; } = [];
    public List<string> OnWarheadStarted { get; set; } = [];
    public List<string> OnWarheadStopped { get; set; } = [];
    public List<string> OnWarheadDetonated { get; set; } = [];
}