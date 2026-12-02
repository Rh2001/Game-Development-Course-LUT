using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The shop drawn on the HUD in the UI Theme's panel, frame and font. On the left, Buy / Sell / Leave; on the
// right, what's for sale (or what the hero can sell) with its price and icon, the hero's euros, and a line about
// the selected item. Up and Down move, Jump (or Submit) picks, Attack (or Cancel) goes back and then closes.
// Interact isn't used inside the menu, for the same reason as the destination menu: it shares a key with Up.
public class ShopMenu : MonoBehaviour
{
    private const int SortingOrder = 12;
    // 280 wide in all, so it fits the 288 unit wide HUD of a 4:3 screen as well as 16:9.
    private const float LeftWidth = 68f;
    private const float LeftHeight = 88f;
    private const float RightWidth = 208f;
    private const float RightHeight = 172f;
    private const float PanelGap = 4f;
    // Half the right panel's height, so the panels sit in the middle of the screen.
    private const float PanelsTop = 86f;
    private const float Inset = 10f;
    private const float HeaderHeight = 16f;
    private const float HeaderGap = 3f;
    private const float RowGap = 2f;
    private const int VisibleRows = 5;
    private const float RowPadding = 10f;
    private const float IconSize = 16f;
    private const float IconGap = 4f;
    private const float SmallText = 0.8f;
    private const float FadeTime = 0.12f;
    private const float UnfocusedBrightness = 0.75f;
    private const float UnselectedBrightness = 0.6f;
    private const float DisabledBrightness = 0.35f;

    private enum Focus { Tabs, Items }

    private static readonly string[] TabNames = { "Buy", "Sell", "Leave" };
    private const int BuyTab = 0;
    private const int SellTab = 1;
    private const int LeaveTab = 2;

    private struct Entry
    {
        public string name;
        public string price;
        public Sprite icon;
        public bool dimmed;
        public bool forSale;
        public Shop.Offer offer;
        public ItemDefinition item;
    }

    private static ShopMenu instance;

    public static bool IsOpen => instance != null && instance.shop != null;

    private Shop shop;
    private HeroController hero;
    private Action onClosed;

    private RectTransform root;
    private CanvasGroup group;
    private RectTransform rightPanel;
    private RectTransform content;
    private readonly List<RectTransform> tabRows = new List<RectTransform>();
    private readonly List<(RectTransform row, int index)> itemRows = new List<(RectTransform, int)>();
    private readonly List<Entry> entries = new List<Entry>();

    private Focus focus;
    private int tab;
    private int selectedItem;
    private int scroll;
    private string message;
    private int openedFrame;
    private Vector2Int lastNavigate;

    private InputAction up;
    private InputAction down;
    private InputAction left;
    private InputAction right;
    private InputAction navigate;
    private InputAction jump;
    private InputAction attack;
    private InputAction submit;
    private InputAction cancel;

    private static UiTheme Theme => UiTheme.Current;
    private static float RowHeight => Theme.FrameHeight;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInstance()
    {
        instance = null;
    }

    // onClosed runs once the player leaves the shop.
    public static void Show(Shop shop, HeroController hero, Action onClosed)
    {
        if (instance == null)
            instance = UiTheme.CreateHudCanvas("Shop Menu", SortingOrder).gameObject.AddComponent<ShopMenu>();

        instance.Open(shop, hero, onClosed);
    }

    private void Awake()
    {
        InputActionAsset actions = InputSystem.actions;
        up = actions.FindAction("Player/LookUp", true);
        down = actions.FindAction("Player/Crouch", true);
        left = actions.FindAction("Player/MoveLeft", true);
        right = actions.FindAction("Player/MoveRight", true);
        jump = actions.FindAction("Player/Jump", true);
        attack = actions.FindAction("Player/Attack", true);
        navigate = actions.FindAction("UI/Navigate", false);
        submit = actions.FindAction("UI/Submit", false);
        cancel = actions.FindAction("UI/Cancel", false);
    }

    private void Open(Shop owner, HeroController customer, Action closed)
    {
        if (shop != null) Close();
        if (root != null) Destroy(root.gameObject);

        shop = owner;
        hero = customer;
        onClosed = closed;
        focus = Focus.Tabs;
        tab = BuyTab;
        selectedItem = 0;
        scroll = 0;
        message = null;
        openedFrame = Time.frameCount;
        lastNavigate = Vector2Int.zero;
        shop.PlayMenuSound(Shop.MenuSound.Open);

        root = NewRect("Panels", transform);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
        root.sizeDelta = Vector2.zero;
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        // Side by side and centred on the screen, their tops lined up.
        float totalWidth = LeftWidth + PanelGap + RightWidth;
        float leftX = -totalWidth / 2f;
        RectTransform leftPanel = CreatePanel("Choices", leftX, PanelsTop, LeftWidth, LeftHeight);
        rightPanel = CreatePanel("Goods", leftX + LeftWidth + PanelGap, PanelsTop, RightWidth, RightHeight);

        tabRows.Clear();
        float innerLeft = LeftWidth - Inset * 2f;
        float listTop = (LeftHeight - (TabNames.Length * (RowHeight + RowGap) - RowGap)) / 2f;
        for (int i = 0; i < TabNames.Length; i++)
        {
            RectTransform row = CreateRow(leftPanel, Inset, listTop + i * (RowHeight + RowGap), innerLeft);
            CreateText(row, TabNames[i], TextAlignmentOptions.Center, 0f, 0f, 1f);
            tabRows.Add(row);
        }

        Refresh();
    }

    // Rebuilds what changes: the list, the euros, the message and every highlight.
    private void Refresh()
    {
        BuildEntries();
        if (entries.Count == 0 && focus == Focus.Items) focus = Focus.Tabs;
        selectedItem = Mathf.Clamp(selectedItem, 0, Mathf.Max(0, entries.Count - 1));
        if (selectedItem < scroll) scroll = selectedItem;
        if (selectedItem >= scroll + VisibleRows) scroll = selectedItem - VisibleRows + 1;
        scroll = Mathf.Clamp(scroll, 0, Mathf.Max(0, entries.Count - VisibleRows));

        for (int i = 0; i < tabRows.Count; i++)
        {
            bool selected = i == tab;
            Paint(tabRows[i], selected, focus == Focus.Tabs ? 1f : UnfocusedBrightness, false);
        }

        if (content != null) Destroy(content.gameObject);
        content = NewRect("Content", rightPanel);
        content.anchorMin = Vector2.zero;
        content.anchorMax = Vector2.one;
        content.offsetMin = content.offsetMax = Vector2.zero;
        itemRows.Clear();

        float innerWidth = RightWidth - Inset * 2f;
        RectTransform header = NewRect("Header", content);
        PlaceTopLeft(header, Inset + RowPadding / 2f, Inset, innerWidth - RowPadding, HeaderHeight);
        CreateText(header, shop.Title, TextAlignmentOptions.Left, 0f, 0f, 1f);
        CreateText(header, $"{hero.Inventory.Money} €", TextAlignmentOptions.Right, 0f, 0f, 1f);

        float listTop = Inset + HeaderHeight + HeaderGap;
        if (tab == LeaveTab)
        {
            ShowNote(listTop, innerWidth, "Come back any time.");
        }
        else if (entries.Count == 0)
        {
            ShowNote(listTop, innerWidth, "You have nothing to sell.");
        }
        else
        {
            for (int i = scroll; i < Mathf.Min(entries.Count, scroll + VisibleRows); i++)
            {
                Entry entry = entries[i];
                RectTransform row = CreateRow(content, Inset, listTop + (i - scroll) * (RowHeight + RowGap), innerWidth);
                float priceRight = RowPadding + (entry.icon != null ? IconSize + IconGap : 0f);
                CreateText(row, entry.name, TextAlignmentOptions.Left, RowPadding, priceRight, 1f);
                CreateText(row, entry.price, TextAlignmentOptions.Right, RowPadding, priceRight, 1f);
                if (entry.icon != null) CreateIcon(row, entry.icon);

                bool selected = focus == Focus.Items && i == selectedItem;
                Paint(row, selected, focus == Focus.Items ? 1f : UnfocusedBrightness, entry.dimmed);
                itemRows.Add((row, i));
            }

            // Dots at the ends of the list when there's more to scroll to.
            float listHeight = VisibleRows * (RowHeight + RowGap) - RowGap;
            if (scroll > 0) ShowMore(listTop - HeaderGap - 4f, innerWidth);
            if (scroll + VisibleRows < entries.Count) ShowMore(listTop + listHeight - 3f, innerWidth);
        }

        RectTransform status = NewRect("Status", content);
        float statusTop = listTop + VisibleRows * (RowHeight + RowGap);
        PlaceTopLeft(status, Inset + RowPadding / 2f, statusTop, innerWidth - RowPadding, RightHeight - Inset + 2f - statusTop);
        TextMeshProUGUI line = CreateText(status, StatusText(), TextAlignmentOptions.Center, 0f, 0f, SmallText);
        line.textWrappingMode = TextWrappingModes.Normal;
    }

    private void BuildEntries()
    {
        entries.Clear();
        if (tab == BuyTab)
        {
            foreach (Shop.Offer offer in shop.Offers(hero))
            {
                string blocked = shop.WhyNotBuyable(hero, offer);
                entries.Add(new Entry
                {
                    name = shop.NameOf(offer),
                    price = shop.PriceLabel(hero, offer),
                    icon = offer.good.icon,
                    dimmed = blocked != null || !shop.CanAfford(hero, offer),
                    forSale = true,
                    offer = offer,
                });
            }
        }
        else if (tab == SellTab)
        {
            foreach ((ItemDefinition item, int count) in shop.Sellable(hero))
            {
                entries.Add(new Entry
                {
                    name = count > 1 ? $"{item.DisplayName} ×{count}" : item.DisplayName,
                    price = $"{shop.SellPrice(item)} €",
                    icon = item.Icon,
                    item = item,
                });
            }
        }
    }

    private string StatusText()
    {
        if (!string.IsNullOrEmpty(message)) return message;
        if (tab == LeaveTab || entries.Count == 0) return "";
        if (focus == Focus.Tabs) return tab == BuyTab ? "Spend your euros on upgrades." : "Trade your gems for euros.";

        Entry entry = entries[selectedItem];
        return entry.forSale ? shop.DescriptionOf(entry.offer) : $"Sells for {shop.SellPrice(entry.item)} € each.";
    }

    // Runs after every Update, so the button press that closes can't also reach the hero once its input is handed back.
    private void LateUpdate()
    {
        UpdateFade();
        if (shop == null || Time.frameCount == openedFrame) return;
        if (hero == null)
        {
            Close();
            return;
        }

        Vector2Int nav = NavigatePressed();
        bool upPressed = up.WasPressedThisFrame() || nav.y > 0;
        bool downPressed = down.WasPressedThisFrame() || nav.y < 0;
        bool leftPressed = left.WasPressedThisFrame() || nav.x < 0;
        bool rightPressed = right.WasPressedThisFrame() || nav.x > 0;
        bool confirm = jump.WasPressedThisFrame() || WasPressed(submit);
        bool back = attack.WasPressedThisFrame() || WasPressed(cancel);
        UpdatePointer(out int clickedTab, out int clickedItem);

        if (clickedTab >= 0)
        {
            SelectTab(clickedTab);
            EnterTab();
        }
        else if (focus == Focus.Tabs)
        {
            if (upPressed) SelectTab((tab + TabNames.Length - 1) % TabNames.Length);
            else if (downPressed) SelectTab((tab + 1) % TabNames.Length);
            else if (confirm || rightPressed) EnterTab();
            else if (back) Close();
        }
        else if (clickedItem >= 0)
        {
            SelectItem(clickedItem);
            Act();
        }
        else
        {
            if (upPressed) SelectItem(selectedItem - 1);
            else if (downPressed) SelectItem(selectedItem + 1);
            else if (confirm) Act();
            else if (back || leftPressed)
            {
                focus = Focus.Tabs;
                message = null;
                shop.PlayMenuSound(Shop.MenuSound.Back);
                Refresh();
            }
        }
    }

    private void SelectTab(int index)
    {
        if (index == tab && focus == Focus.Tabs) return;

        shop.PlayMenuSound(index != tab ? Shop.MenuSound.Move : Shop.MenuSound.Back);
        tab = index;
        focus = Focus.Tabs;
        selectedItem = 0;
        scroll = 0;
        message = null;
        Refresh();
    }

    private void EnterTab()
    {
        if (tab == LeaveTab)
        {
            Close();
            return;
        }

        BuildEntries();
        if (entries.Count == 0) return;

        focus = Focus.Items;
        message = null;
        shop.PlayMenuSound(Shop.MenuSound.Select);
        Refresh();
    }

    private void SelectItem(int index)
    {
        int clamped = Mathf.Clamp(index, 0, Mathf.Max(0, entries.Count - 1));
        if (clamped == selectedItem && focus == Focus.Items) return;

        shop.PlayMenuSound(focus == Focus.Items ? Shop.MenuSound.Move : Shop.MenuSound.Select);
        selectedItem = clamped;
        focus = Focus.Items;
        message = null;
        Refresh();
    }

    private void Act()
    {
        if (selectedItem < 0 || selectedItem >= entries.Count) return;

        Entry entry = entries[selectedItem];
        message = entry.forSale ? shop.Buy(hero, entry.offer) : shop.Sell(hero, entry.item);
        Refresh();
    }

    private void Close()
    {
        if (shop != null) shop.PlayMenuSound(Shop.MenuSound.Close);
        Action closed = onClosed;
        shop = null;
        hero = null;
        onClosed = null;
        closed?.Invoke();
    }

    private Vector2Int NavigatePressed()
    {
        Vector2 value = navigate != null ? navigate.ReadValue<Vector2>() : Vector2.zero;
        var direction = new Vector2Int(value.x < -0.5f ? -1 : value.x > 0.5f ? 1 : 0, value.y < -0.5f ? -1 : value.y > 0.5f ? 1 : 0);
        var pressed = new Vector2Int(direction.x != lastNavigate.x ? direction.x : 0, direction.y != lastNavigate.y ? direction.y : 0);
        lastNavigate = direction;
        return pressed;
    }

    // Moving the mouse over a row selects it; clicking a row picks it.
    private void UpdatePointer(out int clickedTab, out int clickedItem)
    {
        clickedTab = -1;
        clickedItem = -1;
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 position = mouse.position.ReadValue();
        bool moved = mouse.delta.ReadValue() != Vector2.zero;
        bool clicked = mouse.leftButton.wasPressedThisFrame;
        if (!moved && !clicked) return;

        for (int i = 0; i < tabRows.Count; i++)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(tabRows[i], position)) continue;
            if (clicked) clickedTab = i;
            else SelectTab(i);
            return;
        }

        foreach ((RectTransform row, int index) in itemRows)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(row, position)) continue;
            if (clicked) clickedItem = index;
            else SelectItem(index);
            return;
        }
    }

    private static bool WasPressed(InputAction action)
    {
        return action != null && action.WasPressedThisFrame();
    }

    private void UpdateFade()
    {
        if (root == null) return;

        float target = shop != null ? 1f : 0f;
        group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / FadeTime);
        if (target > 0f || group.alpha > 0f) return;

        Destroy(root.gameObject);
        root = null;
        content = null;
        tabRows.Clear();
        itemRows.Clear();
    }

    // ---- Building blocks ----

    private static RectTransform NewRect(string name, Transform parent)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    // x and y are the top left corner, measured right and down from the parent's top left.
    private static void PlaceTopLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(Mathf.Round(x), -Mathf.Round(y));
        rect.sizeDelta = new Vector2(Mathf.Round(width), Mathf.Round(height));
    }

    // x and top are measured from the screen's centre.
    private RectTransform CreatePanel(string name, float x, float top, float width, float height)
    {
        RectTransform panel = NewRect(name, root);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0f, 1f);
        panel.anchoredPosition = new Vector2(Mathf.Round(x), Mathf.Round(top));
        panel.sizeDelta = new Vector2(width, height);

        var background = panel.gameObject.AddComponent<Image>();
        background.raycastTarget = false;
        if (Theme.Panel != null)
        {
            // Tiled rather than sliced, so the braided edges repeat instead of stretching.
            background.sprite = Theme.Panel;
            background.type = Image.Type.Tiled;
        }
        else
        {
            background.color = new Color(0.12f, 0.13f, 0.12f, 0.95f);
        }
        return panel;
    }

    // A row with the theme's label frame behind it, shown only while the row is selected.
    private static RectTransform CreateRow(RectTransform parent, float x, float y, float width)
    {
        RectTransform row = NewRect("Row", parent);
        PlaceTopLeft(row, x, y, width, RowHeight);

        var frame = row.gameObject.AddComponent<Image>();
        frame.sprite = Theme.Frame;
        frame.type = Image.Type.Sliced;
        frame.raycastTarget = false;
        return row;
    }

    private static TextMeshProUGUI CreateText(RectTransform parent, string value, TextAlignmentOptions alignment, float leftInset, float rightInset, float scale)
    {
        var text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(parent, false);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(leftInset, 0f);
        text.rectTransform.offsetMax = new Vector2(-rightInset, 0f);
        if (Theme.Font != null) text.font = Theme.Font;
        text.fontSize = Theme.FontSize * scale;
        text.color = Theme.TextColor;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        text.text = AccentFallback.Compose(value ?? "", text.font);
        return text;
    }

    private static void CreateIcon(RectTransform row, Sprite sprite)
    {
        var icon = new GameObject("Icon", typeof(RectTransform)).AddComponent<Image>();
        icon.rectTransform.SetParent(row, false);
        icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = icon.rectTransform.pivot = new Vector2(1f, 0.5f);
        icon.rectTransform.anchoredPosition = new Vector2(-RowPadding, 0f);
        icon.rectTransform.sizeDelta = new Vector2(IconSize, IconSize);
        icon.sprite = sprite;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
    }

    private void ShowNote(float top, float width, string note)
    {
        RectTransform area = NewRect("Note", content);
        PlaceTopLeft(area, Inset, top, width, VisibleRows * (RowHeight + RowGap) - RowGap);
        TextMeshProUGUI text = CreateText(area, note, TextAlignmentOptions.Center, 0f, 0f, 1f);
        text.color = Theme.TextColor * new Color(UnselectedBrightness, UnselectedBrightness, UnselectedBrightness, 1f);
    }

    private void ShowMore(float top, float width)
    {
        RectTransform area = NewRect("More", content);
        PlaceTopLeft(area, Inset, top, width, 8f);
        TextMeshProUGUI text = CreateText(area, "· · ·", TextAlignmentOptions.Center, 0f, 0f, SmallText);
        text.color = Theme.TextColor * new Color(UnselectedBrightness, UnselectedBrightness, UnselectedBrightness, 1f);
    }

    // The frame shows behind the selected row only. Brightness dims rows in the panel that doesn't have focus,
    // and disabled rows (can't afford, owned, full) are greyed further.
    private static void Paint(RectTransform row, bool selected, float brightness, bool disabled)
    {
        float textLevel = (disabled ? DisabledBrightness : selected ? 1f : UnselectedBrightness) * (selected ? brightness : 1f);
        var textTint = new Color(textLevel, textLevel, textLevel, 1f);

        var frame = row.GetComponent<Image>();
        frame.enabled = selected;
        frame.color = new Color(brightness, brightness, brightness, 1f);

        foreach (TextMeshProUGUI text in row.GetComponentsInChildren<TextMeshProUGUI>())
            text.color = Theme.TextColor * textTint;
        foreach (Image icon in row.GetComponentsInChildren<Image>())
        {
            if (icon != frame) icon.color = disabled ? new Color(0.5f, 0.5f, 0.5f, 1f) : Color.white;
        }
    }
}
