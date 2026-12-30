// SPDX-License-Identifier: GPL-3.0-only
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Island.Visuals;

// A view onto the live OptionsMenu used in both the main and gameplay scenes.
// Read visual properties only. The new canvas has no game scripts, cloned
// controls, persistent callbacks, or EventSystem of its own.
internal sealed class NativeBook : IDisposable
{
    static readonly Stopwatch Clock = Stopwatch.StartNew();
    readonly int order;
    readonly Action<string>? log;
    long retry;
    bool warned;
    Sheet? sheet;

    internal NativeBook(int order, Action<string>? log = null)
    {
        this.order = order;
        this.log = log;
    }

    internal bool Begin(float sw, float sh, bool opened, string title, float width, float rowHeight,
        int rows = 10, bool right = false)
    {
        if (Clock.ElapsedMilliseconds < retry) return false;
        try
        {
            if (sheet != null && !sheet.Alive) Reset();
            if (sheet == null)
            {
                sheet = new Sheet(order);
                warned = false;
                log?.Invoke("Original game interface ready");
            }
            sheet.Layout(sw, sh, opened, title, width, rowHeight, rows, right);
            return true;
        }
        catch (Exception ex) { Fallback(ex); return false; }
    }

    internal bool Put(string text, int row, int column = 0, int columns = 1, bool button = true)
    {
        try { return sheet?.Put(text, row, column, columns, button) ?? false; }
        catch (Exception ex) { Fallback(ex); return false; }
    }

    internal void End()
    {
        try { sheet?.End(); }
        catch (Exception ex) { Fallback(ex); }
    }

    void Fallback(Exception problem)
    {
        Reset();
        retry = Clock.ElapsedMilliseconds + 2500;
        if (warned) return;
        warned = true;
        log?.Invoke("Using standard controls while waiting for the game interface   " +
            problem.GetBaseException().GetType().Name);
    }

    internal void Reset()
    {
        try { sheet?.Destroy(); }
        catch { /* Unity may have already unloaded the scene. */ }
        sheet = null;
        retry = 0;
    }
    public void Dispose() => Reset();

    // Unity calls these actions during its own input pass. Never execute a
    // transfer, load a DLL or mutate the room from a UI event callback.
    sealed class Clicks
    {
        internal Hit? Pending;
        internal int Revision;
        internal long Time;
    }

    sealed class Hit(Clicks sink)
    {
        internal int Revision;
        internal bool Enabled;
        internal void Press()
        {
            if (!Enabled || sink.Pending != null) return;
            sink.Pending = this;
            sink.Revision = Revision;
            sink.Time = Clock.ElapsedMilliseconds;
        }
    }

    sealed class Sheet
    {
        readonly OriginalUI ui = new();
        readonly object source, cover, rings, titleBar, titleText, titleStyle, bodyStyle;
        readonly object buttonEdge, buttonFill, buttonLight, buttonText, buttonStyle;
        readonly object root, controls;
        readonly Clicks clicks = new();
        readonly List<Cell> cells = new();
        int used, styleVersion, previousRows;
        bool open;
        float areaX, areaY, innerWidth, step, lastWidth, lastHeight;
        long refresh;
        string? lastTitle;
        readonly Func<(object? Font, object? Material)> currentFont;
        object? fontOverride, materialOverride, lastFont, lastMaterial;
        readonly List<(object Image, float Density)> images = new();
        float scale = 1;

        internal bool Alive => ui.Exists(root) && ui.Exists(source) && ui.HasInput;

        internal Sheet(int order)
        {
            if (!ui.HasInput) throw new InvalidOperationException("No input system in this scene");
            source = ui.Options();
            var template = ui.Child(source, "ShadowAndPopupWithTitle");
            var binder = ui.Child(template, "BookCover");
            var caption = ui.Child(template, "Content", "Title");
            var list = ui.Child(template, "Content", "VerticalScrollView", "Viewport", "OptionsContent");
            var sample = ui.Child(list, "DefaultOptionsButton");
            titleStyle = ui.Part(ui.Child(caption, "Text"), ui.Text);
            bodyStyle = ui.Part(ui.Child(list, "FontSet", "FontSetLabel"), ui.Text);
            buttonEdge = ui.Part(sample, ui.Image);
            buttonFill = ui.Part(ui.Child(sample, "ButtonFill"), ui.Image);
            buttonLight = ui.Part(ui.Child(sample, "InteractionImage"), ui.Image);
            buttonText = ui.Part(ui.Child(sample, "ButtonText"), ui.Text);
            buttonStyle = ui.Part(ui.Child(sample, "ButtonObject"), ui.Button);
            currentFont = ui.FontSet(buttonText);
            // Never activate OptionsMenu or depend on its visibility.
            root = ui.Create("IslandCoop " + order, null);
            try
            {
                var canvas = ui.Add(root, ui.Canvas);
                if (ui.Read(canvas, "renderMode").ToString() != "ScreenSpaceOverlay")
                    ui.Option(canvas, "renderMode", "ScreenSpaceOverlay");
                ui.Set(canvas, "sortingOrder", order);
                ui.Add(root, ui.Raycaster);
                cover = ui.Create("BookCover", root);
                AttachImage(cover, ui.Part(binder, ui.Image), true);
                Layer(cover, binder, "CoverFrame", 0, 0);
                Layer(cover, binder, "PageShadow", 30, 35, 2.5f);
                Layer(cover, binder, "Page", 40, 40);
                Layer(cover, binder, "Frame", 40, 40);
                rings = ui.Create("Rings", cover);
                AttachImage(rings, ui.Part(ui.Child(template, "Rings"), ui.Image), false);
                titleBar = ui.Create("Title", cover);
                AttachImage(titleBar, ui.Part(caption, ui.Image), false);
                titleText = MakeText(titleBar, "Text");
                controls = ui.Create("Controls", root);
                ui.Place(controls, 0, 0, 0, 0, true);
                ui.Active(root, true);
            }
            catch { ui.Remove(root); throw; }
        }

        readonly List<(object Item, float Width, float Height, float Y)> layers = new();
        object Layer(object parent, object original, string name, float dw, float dh, float y = 0)
        {
            var node = ui.Create(name, parent);
            AttachImage(node, ui.Part(ui.Child(original, name), ui.Image), false);
            layers.Add((node, dw, dh, y));
            return node;
        }

        object AttachImage(object item, object original, bool hit)
        {
            var image = ui.Add(item, ui.Image);
            ui.Set(image, "sprite", ui.Read(original, "sprite"));
            ui.Copy(original, image, "type", "color", "material");
            float density = (float)ui.Read(original, "pixelsPerUnitMultiplier");
            images.Add((image, density));
            ui.Set(image, "pixelsPerUnitMultiplier", density / scale);
            ui.Set(image, "raycastTarget", hit);
            return image;
        }

        object MakeText(object parent, string name)
        {
            object node = ui.Create(name, parent);
            ui.Place(node, 0, 0, -6, -2, true);
            object text = ui.Add(node, ui.Text);
            ui.Set(text, "raycastTarget", false);
            ui.Set(text, "richText", false);
            ui.Set(text, "enableWordWrapping", true);
            ui.Set(text, "enableAutoSizing", true);
            ui.Option(text, "alignment", "Center");
            ui.Option(text, "overflowMode", "Truncate");
            return text;
        }

        void Style(object label, object sample, float height)
        {
            ui.Set(label, "font", fontOverride ?? ui.Read(sample, "font"));
            var material = fontOverride == null ? ui.Value(sample, "fontSharedMaterial") : materialOverride;
            if (material != null) ui.Set(label, "fontSharedMaterial", material);
            ui.Copy(sample, label, "color", "fontStyle");
            float maximum = Math.Max(10f, height * (ReferenceEquals(sample, titleStyle) ? .7f : .56f));
            ui.Set(label, "fontSizeMin", Math.Max(7f, height * .235f));
            ui.Set(label, "fontSizeMax", maximum);
            ui.Set(label, "fontSize", maximum);
        }

        internal void Layout(float sw, float sh, bool expanded, string title, float width, float rowHeight,
            int rows, bool right)
        {
            used = 0;
            float margin = Math.Min(10, sh * .015f);
            float nextStep = Math.Min(rowHeight, (sh - 2 * margin) / (rows + 2.6f));
            float nextWidth = Math.Min(sw - 2 * margin, width + nextStep * .9f);
            bool changed = lastWidth != sw || lastHeight != sh || open != expanded ||
                step != nextStep || lastTitle != title || previousRows != rows;
            if (Clock.ElapsedMilliseconds >= refresh)
            {
                refresh = Clock.ElapsedMilliseconds + 1200;
                (fontOverride, materialOverride) = currentFont();
                object font = fontOverride ?? ui.Read(buttonText, "font");
                object? material = fontOverride == null ? ui.Value(buttonText, "fontSharedMaterial") : materialOverride;
                if (!font.Equals(lastFont) || !Equals(material, lastMaterial))
                {
                    lastFont = font;
                    lastMaterial = material;
                    changed = true;
                }
            }
            if (!changed) return;
            ++styleVersion;
            clicks.Pending = null;
            previousRows = rows;
            step = nextStep;
            open = expanded;
            lastWidth = sw;
            lastHeight = sh;
            lastTitle = title;
            scale = step / 64;
            foreach (var layer in images)
                ui.Set(layer.Image, "pixelsPerUnitMultiplier", layer.Density / scale);
            ui.Active(cover, expanded);
            if (!expanded)
            {
                innerWidth = Math.Min(sw - 2 * margin, Math.Max(92f, step * 2.65f));
                areaX = right ? sw - innerWidth - margin : margin;
                areaY = margin;
                return;
            }
            float left = right ? sw - margin - nextWidth : margin;
            float top = margin + .61f * step;
            // Match the notebook's original 20 unit page inset and 74 unit rings.
            float inset = scale * 28;
            float pageHeight = step * (rows + 1.1f) + 2 * inset;
            ui.Place(cover, left, top, nextWidth, pageHeight);
            foreach (var layer in layers)
                ui.Place(layer.Item, 0, layer.Y * scale, -layer.Width * scale, -layer.Height * scale, true);
            ui.Place(rings, 30 * scale, -35 * scale, nextWidth - 60 * scale, 74 * scale);
            innerWidth = nextWidth - 2 * inset;
            ui.Place(titleBar, inset, inset, innerWidth, step * .93f);
            Style(titleText, titleStyle, step);
            ui.Set(titleText, "text", title);
            areaX = left + inset;
            areaY = top + inset + step * 1.1f;
        }

        sealed class Cell
        {
            internal readonly Hit Hit;
            internal readonly object Holder, Face, Label;
            internal int Row, Column, Columns, Version;
            internal string? Last;
            internal bool Active;
            internal Cell(Sheet book)
            {
                var ui = book.ui;
                Hit = new Hit(book.clicks);
                Holder = ui.Create("Entry", book.controls);
                ui.Active(Holder, false);
                Face = ui.Create("Button", Holder);
                ui.Place(Face, 0, 0, 0, 0, true);
                book.AttachImage(Face, book.buttonEdge, true);
                var fill = ui.Create("ButtonFill", Face);
                ui.Place(fill, 0, 0, -5, -5, true);
                book.AttachImage(fill, book.buttonFill, false);
                var over = ui.Create("InteractionImage", Face);
                ui.Place(over, 0, 0, -5, -5, true);
                var target = book.AttachImage(over, book.buttonLight, false);
                var button = ui.Add(Face, ui.Button);
                ui.Set(button, "targetGraphic", target);
                ui.Copy(book.buttonStyle, button, "colors", "spriteState", "transition");
                object nav = ui.Read(button, "navigation");
                ui.Option(nav, "mode", "None");
                ui.Set(button, "navigation", nav);
                ui.Listen(button, Hit.Press);
                Label = book.MakeText(Holder, "ButtonText");
            }
        }

        internal bool Put(string text, int row, int col, int count, bool clickable)
        {
            if (used >= 48 || row < 0 || count <= 0 || col < 0 || col >= count)
                throw new InvalidOperationException("Unexpected control position");
            if (cells.Count == used) cells.Add(new Cell(this));
            var cell = cells[used++];
            if (!open) { row = col = 0; count = 1; }
            bool moved = !cell.Active || cell.Row != row || cell.Column != col ||
                cell.Columns != count || cell.Version != styleVersion || cell.Hit.Enabled != clickable;
            if (moved)
            {
                ++cell.Hit.Revision;
                float unit = innerWidth / count;
                float gap = Math.Max(2, step * .07f);
                ui.Place(cell.Holder, areaX + unit * col + gap / 2, areaY + row * step + gap / 2, unit - gap, step - gap);
                ui.Active(cell.Face, clickable);
                Style(cell.Label, clickable ? buttonText : bodyStyle, step - gap);
                cell.Row = row;
                cell.Column = col;
                cell.Columns = count;
                cell.Version = styleVersion;
                cell.Hit.Enabled = clickable;
            }
            if (cell.Last != text)
            {
                ++cell.Hit.Revision;
                ui.Set(cell.Label, "text", text);
                cell.Last = text;
            }
            if (!cell.Active)
            {
                ui.Active(cell.Holder, true);
                cell.Active = true;
            }
            if (!clickable || clicks.Pending != cell.Hit || clicks.Revision != cell.Hit.Revision ||
                Clock.ElapsedMilliseconds - clicks.Time > 1200) return false;
            clicks.Pending = null;
            return true;
        }

        internal void End()
        {
            clicks.Pending = null;
            for (int i = used; i < cells.Count; ++i)
            {
                var cell = cells[i];
                if (!cell.Active) continue;
                cell.Hit.Enabled = false;
                ++cell.Hit.Revision;
                cell.Active = false;
                ui.Active(cell.Holder, false);
            }
        }

        internal void Destroy()
        {
            clicks.Pending = null;
            foreach (var cell in cells) cell.Hit.Enabled = false;
            ui.Remove(root);
        }
    }
}
