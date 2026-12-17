using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>The stash, buy, sell, craft and "head out" screens at home. Built in code, in the same style as the backpack.</summary>
public class HomeScreen : MonoBehaviour
{
    const float Cell = 92f, Gap = 8f;
    static readonly int[] WornSlots = { 0, 1, 3, 4 }; // the numbers on the Hotbar, without the machete

    [SerializeField] TMP_FontAsset font;
    [SerializeField] BackpackSlot slotPrefab;
    [SerializeField] PlayerInputReader input;
    [SerializeField] GameObject gameHud;
    [Header("Sounds")]
    [SerializeField] AudioClip moveSound;
    [SerializeField] AudioClip moneySound;
    [SerializeField] AudioClip craftSound;
    [SerializeField] Sprite machetePicture, pistolPicture;

    static readonly Color Ink = new Color(0.914f, 0.894f, 0.839f);
    static readonly Color Quiet = new Color(0.64f, 0.663f, 0.678f);
    static readonly Color Accent = new Color(0.91f, 0.545f, 0.208f);
    static readonly Color Panel = new Color(0.05f, 0.07f, 0.08f, 0.94f);

    class Grid
    {
        public Inventory bag;
        public RectTransform area;
        public TMP_Text title;
        public string name;
        public BackpackSlot[] cells = new BackpackSlot[0];
        public int[] stackAt;
        public Action<int> click, doubleClick;
        public int columns;
        public bool worn; // has a column for what is equipped
    }

    SafeHouse home;
    RectTransform page;
    TMP_Text money, info;
    CanvasGroup group, black;
    AudioSource sound;
    readonly List<Grid> grids = new List<Grid>();
    readonly List<(Button button, SafeHouse.Offer offer)> shelves = new List<(Button, SafeHouse.Offer)>();
    readonly List<(Button button, TMP_Text needs, SafeHouse.Recipe recipe)> plans = new List<(Button, TMP_Text, SafeHouse.Recipe)>();
    readonly List<(TMP_Text count, ItemData item)> materials = new List<(TMP_Text, ItemData)>();
    class Upgrade { public Button button; public TMP_Text dots, cost; public Func<int> price, level; public int max; public string about; }
    readonly List<Upgrade> upgrades = new List<Upgrade>();
    TMP_Text upgradeTitle;
    Button sellOne, sellAll;
    Inventory chosenFrom;
    int selected = -1, openedFrame;
    string message;
    float messageUntil;

    public bool IsOpen { get; private set; }

    void Awake()
    {
        home = GetComponent<SafeHouse>();
        sound = gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false;

        RectTransform root = MakeCanvas("Home Screen", 20, out group);
        Fill(root, new Color(0.01f, 0.015f, 0.02f, 0.72f));
        page = new GameObject("Page", typeof(RectTransform)).GetComponent<RectTransform>();
        page.SetParent(root, false);
        page.sizeDelta = new Vector2(1500f, 860f);
        group.alpha = 0f;
        group.blocksRaycasts = false;

        Fill(MakeCanvas("Fade", 50, out black), Color.black);
        black.alpha = 1f;
        black.blocksRaycasts = false;
    }

    public void Open(HomeStation.Kind station)
    {
        if (IsOpen) return;
        IsOpen = true;
        openedFrame = Time.frameCount;
        home.Tidy();
        Build(station);
        group.alpha = 1f;
        group.blocksRaycasts = true;
        gameHud.SetActive(false);
        input.SetGameplayEnabled(false);
        home.Pack.Changed += Refresh;
        home.Stash.Changed += Refresh;
        Refresh();
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        home.Pack.Changed -= Refresh;
        home.Stash.Changed -= Refresh;
        group.alpha = 0f;
        group.blocksRaycasts = false;
        gameHud.SetActive(true);
        input.SetGameplayEnabled(true);
    }

    void OnDestroy()
    {
        if (!IsOpen) return;
        home.Pack.Changed -= Refresh;
        home.Stash.Changed -= Refresh;
    }

    // Late, so the same Esc press doesn't also open the pause screen
    void LateUpdate()
    {
        if (!IsOpen) return;
        Keyboard keys = Keyboard.current;
        if (keys != null && Time.frameCount > openedFrame &&
            (keys.escapeKey.wasPressedThisFrame || keys.tabKey.wasPressedThisFrame || keys.eKey.wasPressedThisFrame))
        {
            Close();
            return;
        }
        info.text = Time.unscaledTime < messageUntil ? message : Describe();
    }

    // ---- Pages ----

    void Build(HomeStation.Kind station)
    {
        for (int i = page.childCount - 1; i >= 0; i--) Destroy(page.GetChild(i).gameObject);
        grids.Clear();
        shelves.Clear();
        plans.Clear();
        materials.Clear();
        chosenFrom = null;
        upgrades.Clear();
        sellOne = sellAll = null;
        selected = -1;
        messageUntil = 0f;

        bool door = station == HomeStation.Kind.Door;
        string title = station switch
        {
            HomeStation.Kind.Stash => "STASH",
            HomeStation.Kind.Buy => "BUY FROM THE PILOT",
            HomeStation.Kind.Sell => "SELL TO THE PILOT",
            HomeStation.Kind.Craft => "WORKBENCH",
            _ => "HEAD OUT"
        };
        MakeText(page, title, 46f, 0, 0, 900, 60, Ink);
        money = MakeText(page, "", 34f, 900, 8, 600, 50, Accent, TextAlignmentOptions.TopRight);
        info = MakeText(page, "", 25f, 0, 752, 1180, 90, Quiet);
        MakeButton(page, door ? "Not yet" : "Close", 1250, 752, 250, 58, Close);

        RectTransform left = Section(0, 600), right = Section(624, 876);
        switch (station)
        {
            case HomeStation.Kind.Stash: BuildStash(left, right); break;
            case HomeStation.Kind.Buy: BuildBuy(left, right); break;
            case HomeStation.Kind.Sell: BuildSell(left, right); break;
            case HomeStation.Kind.Craft: BuildCraft(left, right); break;
            default: BuildDoor(left, right); break;
        }
    }

    void BuildStash(RectTransform left, RectTransform right)
    {
        MakeGrid(left, home.Pack, "Backpack", 5, i => Move(home.Pack, i, home.Stash, "The stash is full."));
        MakeGrid(right, home.Stash, "Stash", 8, i => Move(home.Stash, i, home.Pack, "That doesn't fit in your backpack."));
        MakeButton(left, "Store everything", 24, 562, 552, 56, () =>
        {
            for (int i = 0; i < home.Pack.StackCount; i++) SafeHouse.Move(home.Pack, i, home.Stash);
            Play(moveSound);
        });
    }

    void BuildSell(RectTransform left, RectTransform right)
    {
        MakeGrid(left, home.Pack, "Backpack", 5, i => Choose(home.Pack, i), i => SellStack(home.Pack, i));
        MakeGrid(right, home.Stash, "Stash", 8, i => Choose(home.Stash, i), i => SellStack(home.Stash, i));
        sellAll = MakeButton(left, "", 24, 562, 552, 56, () => Earned(home.SellValuables()));
        sellOne = MakeButton(right, "", 24, 576, 828, 50, () => SellStack(chosenFrom, selected));
    }

    void BuildCraft(RectTransform left, RectTransform right)
    {
        MakeText(left, "What you have", 28f, 24, 18, 400, 40, Ink);
        MakeText(left, "Backpack and stash together", 22f, 24, 54, 500, 34, Quiet);
        foreach (SafeHouse.Recipe recipe in home.Recipes)
            foreach (ItemStack need in recipe.needs)
            {
                if (materials.Exists(m => m.item == need.item)) continue;
                float y = 100 + materials.Count * 84;
                MakeIcon(left, need.item, 24, y, 70);
                MakeText(left, need.item.rarity.Paint(need.item.displayName), 27f, 116, y, 320, 70, Ink, TextAlignmentOptions.Left);
                materials.Add((MakeText(left, "", 30f, 440, y, 130, 70, Ink, TextAlignmentOptions.Right), need.item));
            }

        MakeText(right, "What you can make", 28f, 24, 18, 600, 40, Ink);
        for (int n = 0; n < home.Recipes.Count; n++)
        {
            SafeHouse.Recipe recipe = home.Recipes[n];
            Button b = MakeButton(right, "", 24 + n % 2 * 418, 66 + n / 2 * 112, 410, 106, () => Craft(recipe));
            MakeIcon(b.transform, recipe.makes, 14, 12, 82);
            MakeText(b.transform, recipe.makes.displayName + (recipe.amount > 1 ? $" x{recipe.amount}" : ""), 25f, 114, 8, 286, 34, Ink);
            plans.Add((b, MakeText(b.transform, "", 20f, 114, 44, 286, 58, Quiet), recipe));
        }
    }

    void BuildBuy(RectTransform left, RectTransform right)
    {
        MakeGrid(left, home.Pack, "Backpack", 5, _ => { });
        MakeText(right, "For sale", 28f, 24, 18, 400, 40, Ink);
        int n = 0;
        foreach (SafeHouse.Offer offer in home.Offers)
        {
            Button b = MakeButton(right, "", 24 + n % 2 * 418, 66 + n / 2 * 75, 410, 69, () => Buy(offer));
            MakeIcon(b.transform, offer.item, 14, 6, 57);
            MakeText(b.transform, offer.item.displayName + (offer.amount > 1 ? $" x{offer.amount}" : ""), 24f, 90, 4, 220, 60, Ink, TextAlignmentOptions.Left);
            MakeText(b.transform, $"${offer.price:N0}", 26f, 306, 4, 88, 60, Accent, TextAlignmentOptions.Right);
            shelves.Add((b, offer));
            n++;
        }
        upgradeTitle = MakeText(right, "", 28f, 24, 448, 828, 40, Ink);
        AddUpgrade(right, "Backpack", "Four more slots. Dying empties it, but never makes it smaller.", RaidProgress.Upgrades, () => RaidProgress.Level, () => RaidProgress.Price,
            () => home.BuyBackpack(), () => $"Your backpack now holds {RaidProgress.Capacity} slots.");
        foreach (Gear gear in Enum.GetValues(typeof(Gear)))
            AddUpgrade(right, gear.ToString(), GearUpgrades.Describe(gear) + " You keep it, even when you die.", GearUpgrades.MaxLevel(gear), () => GearUpgrades.Level(gear), () => GearUpgrades.Price(gear),
                () => GearUpgrades.Buy(gear), () => $"Your {gear.ToString().ToLower()} is now level {GearUpgrades.Level(gear)}.");
    }

    void AddUpgrade(RectTransform parent, string label, string about, int max, Func<int> level, Func<int> price, Func<bool> buy, Func<string> thanks)
    {
        Button b = MakeButton(parent, "", 24 + upgrades.Count * 167, 490, 160, 128, () =>
        {
            if (!buy()) return;
            Play(moneySound);
            Say(thanks());
            Refresh();
        });
        MakeText(b.transform, label, 25f, 0, 12, 160, 34, Ink, TextAlignmentOptions.Center);
        upgrades.Add(new Upgrade
        {
            button = b, level = level, price = price, max = max, about = $"{label} upgrade\n{about}",
            dots = MakeText(b.transform, "", 44f, 0, 42, 160, 38, Quiet, TextAlignmentOptions.Center),
            cost = MakeText(b.transform, "", 25f, 0, 84, 160, 34, Accent, TextAlignmentOptions.Center)
        });
    }

    void BuildDoor(RectTransform left, RectTransform right)
    {
        MakeGrid(left, home.Pack, "Your loadout", 5, _ => { });
        MakeText(left, home.HasGun ? "Your machete comes along. If you die, you lose everything in here."
            : "<color=#D9482F>There is no gun in here, so you would only have your machete.</color>", 22f, 24, 474, 552, 62, Quiet);
        BigButton(left, "Go with my loadout", 552, 552, () => Leave(false));

        MakeText(right, "Free loadout", 28f, 24, 18, 600, 40, Ink);
        foreach ((Sprite picture, string label, float x) in new[] { (machetePicture, "Machete", 24f), (pistolPicture, "Pistol, 12 + 24 rounds", 442f) })
        {
            RectTransform card = MakeBox(right, new Color(0.133f, 0.188f, 0.247f, 0.88f), x, 78, 410, 190).rectTransform;
            Image image = MakeBox(card, Color.white, 125, 12, 160, 128);
            image.sprite = picture;
            image.preserveAspect = true;
            MakeText(card, label, 25f, 0, 146, 410, 34, Ink, TextAlignmentOptions.Center);
        }
        MakeText(right, "Costs nothing. Your own things stay here, so there is nothing to lose.\nWhat you find is yours if you make it out.\n\n" +
            "Either way: keys and locks reset every raid, and your stash, money and upgrades are always safe.", 24f, 24, 290, 828, 240, Quiet);
        BigButton(right, "Go with the free loadout", 828, 552, () => Leave(true));
    }

    void Leave(bool free)
    {
        Close();
        home.SetOut(free);
    }

    void BigButton(RectTransform parent, string label, float width, float y, Action action) =>
        MakeButton(parent, label, 24, y, width, 70, action).GetComponentInChildren<TMP_Text>().fontSize = 30f;

    // ---- What the buttons do ----

    void Move(Inventory from, int slot, Inventory to, string full)
    {
        if (slot < 0) return;
        if (SafeHouse.Move(from, slot, to)) Play(moveSound);
        else Say(full);
    }

    void Buy(SafeHouse.Offer offer)
    {
        if (!home.Buy(offer)) { Say("That doesn't fit in your backpack."); return; }
        Play(moneySound);
        Say($"Bought {offer.item.displayName}.");
        Refresh();
    }

    void Choose(Inventory from, int slot)
    {
        chosenFrom = from;
        selected = slot;
        Refresh();
    }

    void SellStack(Inventory from, int slot)
    {
        if (from != null && slot >= 0) Earned(home.Sell(from, slot));
    }

    void Craft(SafeHouse.Recipe recipe)
    {
        bool packed = home.Pack.Fits(recipe.makes, recipe.amount);
        if (!home.Craft(recipe)) { Say("There is no room left in your backpack or stash."); return; }
        Play(craftSound);
        Say($"Made {recipe.makes.displayName}{(recipe.amount > 1 ? $" x{recipe.amount}" : "")}. It is in your {(packed ? "backpack" : "stash")}.");
    }

    void Earned(int value)
    {
        if (value <= 0) return;
        Play(moneySound);
        Say($"Sold for ${value:N0}.");
        Refresh();
    }

    void Say(string text)
    {
        message = text;
        messageUntil = Time.unscaledTime + 2.5f;
    }

    void Play(AudioClip clip)
    {
        if (clip != null) sound.PlayOneShot(clip, 0.5f);
    }

    // ---- Drawing ----

    void Refresh()
    {
        money.text = $"${RaidProgress.Cash:N0}";
        if (chosenFrom == null || selected >= 0 && chosenFrom.GetSlot(selected).IsEmpty) selected = -1;
        foreach (Grid g in grids) Draw(g);

        foreach ((Button button, SafeHouse.Offer offer) in shelves)
            button.interactable = RaidProgress.Cash >= offer.price;
        foreach ((TMP_Text count, ItemData item) in materials)
        {
            int owned = home.Owned(item);
            count.text = owned.ToString();
            count.color = owned > 0 ? Ink : Quiet;
        }
        foreach ((Button button, TMP_Text needs, SafeHouse.Recipe recipe) in plans)
        {
            button.interactable = home.CanMake(recipe);
            needs.text = string.Join("\n", Array.ConvertAll(recipe.needs, n =>
                $"<color={(home.Owned(n.item) >= n.amount ? "#7FD083" : "#D9482F")}>{n.amount}</color> {n.item.displayName}"));
        }
        if (sellOne != null)
        {
            ItemStack s = selected >= 0 ? chosenFrom.GetSlot(selected) : null;
            sellOne.interactable = s != null;
            SetLabel(sellOne, s == null ? "Pick something to sell" : $"Sell {Named(s)}    ${s.item.value * s.amount:N0}");
            int loot = home.ValuablesWorth();
            sellAll.interactable = loot > 0;
            SetLabel(sellAll, loot > 0 ? $"Sell all valuables    ${loot:N0}" : "No valuables to sell");
        }
        foreach (Upgrade u in upgrades)
        {
            int price = u.price(), level = u.level();
            u.button.interactable = price > 0 && RaidProgress.Cash >= price;
            u.dots.text = $"<color=#E88B35>{new string('•', level)}</color>{new string('•', u.max - level)}";
            u.cost.text = price == 0 ? "Maxed out" : $"${price:N0}";
        }
        if (upgrades.Count > 0) upgradeTitle.text = GearUpgrades.AllMaxed ? "Upgrades: everything is maxed out" : "Upgrades";
    }

    void Draw(Grid g)
    {
        if (g.cells.Length != CellCount(g)) FillGrid(g);
        g.title.text = $"{g.name}   <color=#A3A9AD>{g.bag.UsedSlots} / {g.bag.SlotCount}</color>";
        int space = g.bag.SlotCount;
        BackpackGrid.Draw(g.bag, g.cells, g.stackAt, space, g.columns, g.bag == chosenFrom ? selected : -1);
        for (int cell = space; cell < g.cells.Length; cell++)
        {
            int at = g.stackAt[cell] = g.bag.WornIndex(WornSlots[cell - space]);
            g.cells[cell].Refresh(at < 0 ? null : g.bag.GetSlot(at), at >= 0 && g.bag == chosenFrom && at == selected);
        }
    }

    /// <summary>The line at the bottom: what the mouse is over.</summary>
    string Describe()
    {
        Vector2 mouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        foreach (Grid g in grids)
            for (int c = 0; c < g.cells.Length; c++)
            {
                if (g.stackAt[c] < 0 || !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)g.cells[c].transform, mouse)) continue;
                ItemStack s = g.bag.GetSlot(g.stackAt[c]);
                if (!s.IsEmpty) return $"{s.item.rarity.Paint(Named(s))}    ${s.item.value * s.amount:N0}\n{s.item.description}";
            }
        foreach ((Button button, SafeHouse.Offer offer) in shelves)
            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)button.transform, mouse))
                return $"<color=#E9E4D6>{offer.item.displayName}</color>\n{offer.item.description}";
        foreach (Upgrade u in upgrades)
            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)u.button.transform, mouse)) return u.about;
        foreach ((Button button, TMP_Text _, SafeHouse.Recipe recipe) in plans)
            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)button.transform, mouse))
                return $"{recipe.makes.rarity.Paint(recipe.makes.displayName)}\n{recipe.makes.description}";
        return plans.Count > 0 ? "Search crates, lockers and toolboxes in the forest to find materials."
            : sellOne != null ? "Click an item to choose it. Double-click to sell it straight away."
            : grids.Count > 1 ? "Click an item to move it to the other side." : "";
    }

    static string Named(ItemStack s) => s.item.displayName + (s.amount > 1 ? $" x{s.amount}" : "");

    // ---- Building blocks ----

    void MakeGrid(RectTransform parent, Inventory bag, string title, int columns, Action<int> click, Action<int> doubleClick = null)
    {
        var g = new Grid { bag = bag, name = title, columns = columns, click = click, doubleClick = doubleClick, worn = bag == home.Pack };
        if (g.worn) MakeText(parent, "Equipped", 20f, 469, 34, 130, 30, Quiet, TextAlignmentOptions.Center);
        g.title = MakeText(parent, "", 28f, 24, 18, 560, 40, Ink);
        g.area = new GameObject("Slots", typeof(RectTransform)).GetComponent<RectTransform>();
        g.area.SetParent(parent, false);
        Place(g.area, 24, 70, columns * (Cell + Gap), 480);
        grids.Add(g);
        FillGrid(g);
    }

    static int CellCount(Grid g) => g.bag.SlotCount + (g.worn ? WornSlots.Length : 0);

    void FillGrid(Grid g)
    {
        float size = g.worn ? Cell - Gap : Cell, step = size + Gap; // a bit smaller, so the extra column fits
        int space = g.bag.SlotCount;
        foreach (BackpackSlot old in g.cells) Destroy(old.gameObject);
        g.cells = new BackpackSlot[CellCount(g)];
        g.stackAt = new int[g.cells.Length];
        for (int i = 0; i < g.cells.Length; i++)
        {
            int cell = i;
            g.cells[i] = Instantiate(slotPrefab, g.area);
            Place((RectTransform)g.cells[i].transform, i < space ? i % g.columns * step : g.columns * step + Gap, (i < space ? i / g.columns : i - space) * step, size, size);
            g.cells[i].Setup(i, _ => g.click(g.stackAt[cell]), () => g.doubleClick?.Invoke(g.stackAt[cell]), size, Gap);
        }
    }

    RectTransform Section(float x, float width)
    {
        Image box = MakeBox(page, Panel, x, 84, width, 640);
        box.raycastTarget = true;
        return box.rectTransform;
    }

    Button MakeButton(Transform parent, string label, float x, float y, float width, float height, Action pressed)
    {
        Image back = MakeBox(parent, Color.white, x, y, width, height);
        back.raycastTarget = true;
        var b = back.gameObject.AddComponent<Button>();
        ColorBlock colors = b.colors;
        colors.normalColor = colors.selectedColor = new Color(0.16f, 0.19f, 0.2f);
        colors.highlightedColor = new Color(0.27f, 0.31f, 0.32f);
        colors.pressedColor = new Color(0.36f, 0.4f, 0.4f);
        colors.disabledColor = new Color(0.1f, 0.12f, 0.13f);
        colors.fadeDuration = 0.06f;
        b.colors = colors;
        b.onClick.AddListener(() => pressed());
        MakeText(back.transform, label, 25f, 0, 0, width, height, Ink, TextAlignmentOptions.Center).name = "Label";
        return b;
    }

    static void SetLabel(Button b, string text) => b.transform.Find("Label").GetComponent<TMP_Text>().text = text;

    TMP_Text MakeText(Transform parent, string words, float size, float x, float y, float width, float height, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
    {
        var t = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        if (font != null) t.font = font;
        t.text = words;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        Place(t.rectTransform, x, y, width, height);
        return t;
    }

    static void MakeIcon(Transform parent, ItemData item, float x, float y, float size)
    {
        Image icon = MakeBox(parent, Color.white, x, y, size, size);
        icon.sprite = item.icon;
        icon.enabled = item.icon != null;
        icon.preserveAspect = true;
    }

    static Image MakeBox(Transform parent, Color color, float x, float y, float width, float height)
    {
        var image = new GameObject("Box", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = false;
        Place(image.rectTransform, x, y, width, height);
        return image;
    }

    static void Fill(Transform parent, Color color)
    {
        Image image = MakeBox(parent, color, 0, 0, 0, 0);
        image.raycastTarget = true;
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
    }

    static void Place(RectTransform r, float x, float y, float width, float height)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(width, height);
    }

    RectTransform MakeCanvas(string title, int order, out CanvasGroup all)
    {
        var go = new GameObject(title, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        go.transform.SetParent(transform, false);
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        all = go.GetComponent<CanvasGroup>();
        return (RectTransform)go.transform;
    }

    public IEnumerator Fade(float from, float to, float time)
    {
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            black.alpha = Mathf.Lerp(from, to, t / time);
            yield return null;
        }
        black.alpha = to;
    }
}
