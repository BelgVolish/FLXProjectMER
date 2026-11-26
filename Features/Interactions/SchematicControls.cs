using AdminToys;
using Exiled.API.Features;
using LabApi.Events.Arguments.PlayerEvents;
using MEC;
using ProjectMER.Events.Arguments;
using ProjectMER.Features.Objects;
using UnityEngine;

namespace ProjectMER.Features.Interactions;

/// <summary>
///     Пульты на схематиках (флаг <c>interactive_controls</c>): рычаги, вентили и кнопки по E переключают каналы,
///     каналы включают свет, светящиеся грани и вращение роторов.
///     Группа «ИО:&lt;Рычаг|Вентиль|Кнопка&gt;:&lt;канал&gt;[:0]» — пульт («:0» — канал выключен на старте); в ней «Ход» — подвижная часть,
///     «Лампа» — индикатор, InvisibleInteractableToy «E» — мишень. Группа «@&lt;канал&gt;» горит при вкл., «@!&lt;канал&gt;» — при выкл.;
///     в ней лампы, светящиеся примитивы (цвет с компонентой &gt; 1) и группы «Ротор[:&lt;°/с&gt;]» (вращение по локальной Y).
///     Подвижное должно быть в группе из mero.exclude_objects, иначе MERO снимет его с сервера.
/// </summary>
public static class SchematicControls
{
    private static readonly Color LampOn = new(0.3f, 3.2f, 0.8f, 1f);
    private static readonly Color LampOff = new(3.2f, 0.35f, 0.25f, 1f);
    private static readonly Color Dark = new(0.16f, 0.17f, 0.18f, 1f);
    private static readonly Dictionary<SchematicObject, Board> Boards = new();
    private static CoroutineHandle _spin;

    /// <summary>
    ///     Подписывает модуль на события схематиков и игроков.
    /// </summary>
    public static void Register()
    {
        Events.Handlers.Schematic.SchematicSpawned += OnSpawned;
        Events.Handlers.Schematic.SchematicDestroyed += OnDestroyed;
        LabApi.Events.Handlers.PlayerEvents.InteractedToy += OnInteracted;
        LabApi.Events.Handlers.PlayerEvents.SearchedToy += OnSearched;
    }

    private static void OnSpawned(SchematicSpawnedEventArgs ev)
    {
        if (!ProjectMER.Singleton.Config!.InteractiveControls || ev.Schematic == null)
            return;

        Board board = Board.Scan(ev.Schematic);
        if (board.Controls.Count == 0 && board.Bindings.Count == 0)
            return;

        Boards[ev.Schematic] = board;
        board.ApplyAll();
        Log.Info($"Пульты «{ev.Name}»: пультов {board.Controls.Count}, каналов {board.State.Count}, привязок {board.Bindings.Count}");
        if (!_spin.IsRunning)
            _spin = Timing.RunCoroutine(Spin());
    }

    private static void OnDestroyed(SchematicDestroyedEventArgs ev) => Boards.Remove(ev.Schematic);

    private static void OnInteracted(PlayerInteractedToyEventArgs ev) => Use(ev.Player?.ReferenceHub, ev.Interactable?.Base);

    private static void OnSearched(PlayerSearchedToyEventArgs ev) => Use(ev.Player?.ReferenceHub, ev.Interactable?.Base);

    private static void Use(ReferenceHub? hub, InvisibleInteractableToy? toy)
    {
        if (hub == null || toy == null || toy.name != "E" || toy.transform.parent is not { } root || !root.name.StartsWith("ИО:"))
            return;

        SchematicObject schematic = root.GetComponentInParent<SchematicObject>();
        if (schematic == null || !Boards.TryGetValue(schematic, out Board board))
            return;

        Control? control = board.Controls.Find(x => x.Root == root);
        Player player = Player.Get(hub);
        if (control == null || player == null || player.IsScp || control.Busy)
            return;

        bool on = !board.State[control.Channel];
        board.State[control.Channel] = on;
        Timing.RunCoroutine(Animate(board, control, on));
        player.ShowHint($"<color=#DDD046>{control.Channel}</color>: {(on ? "<color=#4CE070>ВКЛ.</color>" : "<color=#E03A2E>ВЫКЛ.</color>")}", 2f);
        Log.Debug($"{player.Nickname}: {control.Kind} «{control.Channel}» → {(on ? "вкл." : "выкл.")}");
    }

    private static IEnumerator<float> Animate(Board board, Control control, bool on)
    {
        control.Busy = true;
        Transform? move = control.Move;
        if (move != null)
        {
            float time = control.Kind switch { "Вентиль" => 1f, "Кнопка" => 0.25f, _ => 0.3f };
            Quaternion from = move.localRotation;
            for (float t = 0f; t < time && move != null; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / time);
                switch (control.Kind)
                {
                    case "Вентиль":
                        move.localRotation = control.Rest * Quaternion.Euler(0f, (on ? 720f : -720f) * k, 0f);
                        break;
                    case "Кнопка":
                        move.localPosition = control.RestPosition + Vector3.down * (0.03f * Mathf.Sin(k * Mathf.PI));
                        break;
                    default:
                        move.localRotation = Quaternion.Slerp(from, LeverRotation(on), k);
                        break;
                }

                yield return Timing.WaitForOneFrame;
            }
        }

        control.Busy = false;
        if (board.Schematic != null)
            board.Apply(control.Channel);
    }

    private static Quaternion LeverRotation(bool on) => Quaternion.Euler(on ? -30f : -150f, 0f, 0f);

    private static IEnumerator<float> Spin()
    {
        while (Boards.Count > 0)
        {
            float dt = Time.deltaTime;
            foreach (SchematicObject dead in Boards.Keys.Where(x => x == null).ToList())
                Boards.Remove(dead);

            foreach (Board board in Boards.Values)
            {
                foreach (Binding binding in board.Bindings)
                {
                    if (!board.Lit(binding))
                        continue;

                    foreach ((Transform rotor, float speed) in binding.Rotors)
                    {
                        if (rotor != null)
                            rotor.localRotation *= Quaternion.Euler(0f, speed * dt, 0f);
                    }
                }
            }

            yield return Timing.WaitForOneFrame;
        }
    }

    // светящиеся грани — HDR-цвет (компонента > 1)
    private static bool IsGlow(Color c) => c.r > 1f || c.g > 1f || c.b > 1f;

    private sealed class Control
    {
        public Transform Root = null!;
        public string Kind = "";
        public string Channel = "";
        public Transform? Move;
        public Quaternion Rest;
        public Vector3 RestPosition;
        public bool Busy;
        public readonly List<PrimitiveObjectToy> Lamps = new();
    }

    private sealed class Binding
    {
        public string Channel = "";
        public bool Inverse;
        public readonly List<(LightSourceToy Toy, float Intensity)> Lights = new();
        public readonly List<(PrimitiveObjectToy Toy, Color Color)> Glows = new();
        public readonly List<(Transform Rotor, float Speed)> Rotors = new();
    }

    private sealed class Board
    {
        public SchematicObject Schematic = null!;
        public readonly Dictionary<string, bool> State = new();
        public readonly List<Control> Controls = new();
        public readonly List<Binding> Bindings = new();

        public static Board Scan(SchematicObject schematic)
        {
            Board board = new() { Schematic = schematic };
            foreach (Transform t in schematic.GetComponentsInChildren<Transform>(true))
            {
                string name = t.name;
                if (name.StartsWith("ИО:"))
                {
                    string[] parts = name.Split(':');
                    if (parts.Length < 3 || parts[2].Length == 0)
                        continue;

                    Control control = new() { Root = t, Kind = parts[1], Channel = parts[2], Move = t.Find("Ход") };
                    if (control.Move != null)
                    {
                        control.Rest = control.Move.localRotation;
                        control.RestPosition = control.Move.localPosition;
                    }

                    foreach (Transform c in t.GetComponentsInChildren<Transform>(true))
                    {
                        if (c.name == "Лампа" && c.TryGetComponent(out PrimitiveObjectToy lamp))
                            control.Lamps.Add(lamp);
                    }

                    board.Controls.Add(control);
                    if (!board.State.ContainsKey(control.Channel))
                        board.State[control.Channel] = parts.Length < 4 || parts[3] != "0";
                }
                else if (name.Length > 1 && name[0] == '@')
                {
                    bool inverse = name.StartsWith("@!");
                    Binding binding = new() { Channel = name.Substring(inverse ? 2 : 1), Inverse = inverse };
                    foreach (Transform c in t.GetComponentsInChildren<Transform>(true))
                    {
                        if (c.TryGetComponent(out LightSourceToy light))
                            binding.Lights.Add((light, light.LightIntensity));
                        else if (c.TryGetComponent(out PrimitiveObjectToy prim) && prim.PrimitiveFlags != PrimitiveFlags.None && IsGlow(prim.MaterialColor))
                            binding.Glows.Add((prim, prim.MaterialColor));

                        if (c.name.StartsWith("Ротор"))
                        {
                            int colon = c.name.IndexOf(':');
                            float speed = colon > 0 && float.TryParse(c.name.Substring(colon + 1), System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out float s) ? s : 180f;
                            binding.Rotors.Add((c, Mathf.Clamp(speed, -900f, 900f)));
                        }
                    }

                    board.Bindings.Add(binding);
                }
            }

            foreach (Binding binding in board.Bindings)
            {
                if (!board.State.ContainsKey(binding.Channel))
                    board.State[binding.Channel] = true;
            }

            return board;
        }

        public bool Lit(Binding binding) => State[binding.Channel] != binding.Inverse;

        public void ApplyAll()
        {
            foreach (string channel in State.Keys)
                Apply(channel);
        }

        public void Apply(string channel)
        {
            bool on = State[channel];
            foreach (Binding binding in Bindings)
            {
                if (binding.Channel != channel)
                    continue;

                bool lit = Lit(binding);
                foreach ((LightSourceToy toy, float intensity) in binding.Lights)
                {
                    if (toy != null)
                        toy.NetworkLightIntensity = lit ? intensity : 0f;
                }

                foreach ((PrimitiveObjectToy toy, Color color) in binding.Glows)
                {
                    if (toy != null)
                        toy.NetworkMaterialColor = lit ? color : Dark;
                }
            }

            foreach (Control control in Controls)
            {
                if (control.Channel != channel)
                    continue;

                foreach (PrimitiveObjectToy lamp in control.Lamps)
                {
                    if (lamp != null)
                        lamp.NetworkMaterialColor = on ? LampOn : LampOff;
                }

                if (control.Kind == "Рычаг" && control.Move != null && !control.Busy)
                    control.Move.localRotation = LeverRotation(on);
            }
        }
    }
}
