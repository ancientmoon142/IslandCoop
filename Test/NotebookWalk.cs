// SPDX-License-Identifier: GPL-3.0-only
using Island;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

public static partial class Tests
{
    // Walk the complete local catalogue by clicking pooled uGUI buttons. Use
    // positions instead of titles because multiple entries can share a title.
    // Exceptions and reports contain no strings from the local game.
    static (int Entries, int Descriptions, int Pages, int Taps, int Chapters) WalkNotebook()
    {
        using var scene = new MenuScene();
        var state = new Session(new Game()) { Visible = true };
        state.Tick();
        var panel = new Overlay(state);
        int entries = 0, descriptions = 0, pages = 0, taps = 0, chapters = 0;
        char[] separators = { '\u00b7', '\u2022', '\u3002', '/', '\u3001', '\uff0c', '|' };
        const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidDataException($"Notebook entry {entries}   {message}");
        }
        object Field(object instance, string key) => instance.GetType().GetField(key, Instance).GetValue(instance);
        object Sheet() => Field(Field(panel, "bookView"), "sheet");
        void Inspect(string page)
        {
            Require(Field(panel, "page").ToString() == page, "wrong page " + page);
            Require(Sheet() != null && MenuScene.Fits(), "control boundaries");
            foreach (var text in MenuScene.Labels)
                Require(!text.richText && !string.IsNullOrWhiteSpace(text.text) &&
                    text.text.IndexOfAny(separators) < 0, "invalid label");
        }
        Button ButtonAt(int row, int column)
        {
            foreach (object cell in (IList)Field(Sheet(), "cells"))
            {
                if (!(bool)Field(cell, "Active") || (int)Field(cell, "Row") != row ||
                    (int)Field(cell, "Column") != column) continue;
                var face = (GameObject)Field(cell, "Face");
                if (face.activeInHierarchy) return face.GetComponent<Button>();
            }
            return null;
        }
        void Press(int row, int column, string expected)
        {
            var button = ButtonAt(row, column);
            Require(button != null, $"missing button {row} {column}");
            button.onClick.Invoke();
            taps++;
            panel.Draw();
            panel.Draw();
            Inspect(expected);
        }
        void Load(Shelf section)
        {
            var book = state.Book;
            Require(book?.Section == section, "section " + section);
            for (int i = 0; i < 9000 && !book.Done; i++) book.Advance();
            Require(book.Done && !book.Partial, "incomplete " + section);
            panel.Draw();
            Inspect("List");
        }
        void Contents()
        {
            var matches = (GuideEntry[])Field(panel, "matches");
            Require(matches.Length == state.Book.Entries.Count && matches.Length > 0, "unfiltered results");
            for (int i = 0; i < matches.Length; i++)
            {
                if (i > 0 && i % 5 == 0) Press(8, 3, "List");
                Require((int)Field(panel, "pageNumber") == i / 5, "wrong results page");
                Press(3 + i % 5, 0, "Details");
                entries++;
                Require(ReferenceEquals(Field(panel, "chosen"), matches[i]), "opened a different item");
                Press(3, 0, "Description");
                descriptions++;
                int count = Math.Max(1, (((string[])Field(panel, "notes")).Length + 5) / 6);
                for (int page = 0; page < count; page++)
                {
                    if (page > 0) Press(8, 2, "Description");
                    Require((int)Field(panel, "notePage") == page, "wrong description page");
                    pages++;
                }
                Press(1, 0, "Details");
                Press(1, 0, "List");
            }
        }

        try
        {
            Require(state.Current != null, "missing test character");
            panel.Draw();
            foreach (bool chinese in new[] { false, true })
            {
                if (chinese)
                {
                    Press(0, 1, "Closed");
                    Screen.width = 720;
                    Screen.height = 1600;
                    panel.Draw();
                }
                Require(state.Game.UseLocalized == chinese, "language selection");
                Press(9, 0, "Index");
                Press(2, 0, "Survivors");
                chapters++;
                for (int choice = 0; choice < 6; choice++)
                {
                    Press(2 + choice / 2, choice % 2, "List");
                    Load(Shelf.Character);
                    Require((int)state.Book.Preview == choice, "survivor selection");
                    Press(1, 0, "Survivors");
                }
                Press(1, 0, "Index");
                for (int id = 1; id < (int)Shelf.Related; id++)
                {
                    var section = (Shelf)id;
                    Press(2 + id / 2, id % 2, "List");
                    Load(section);
                    chapters++;
                    if (section is Shelf.Cards or Shelf.Almanac or Shelf.Notes) Contents();
                    Press(1, 0, "Index");
                }
                Press(1, 2, "Closed");
            }
            Require(scene.Invocations == 0 && GameLoad.Instance.Writes == 0 && GameManager.Instance.Calls == 0,
                "unexpected settings change game action or save");
            return (entries, descriptions, pages, taps, chapters);
        }
        finally
        {
            state.Reset();
            typeof(Overlay).GetMethod("ResetView", Instance).Invoke(panel, null);
        }
    }
}
