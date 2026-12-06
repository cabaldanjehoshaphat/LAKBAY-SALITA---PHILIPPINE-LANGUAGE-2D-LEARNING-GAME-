using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// GameMaintenance
/// The maintenance desk of Lakbay Salita. Click the asset Assets/Main/Scripts/Game Maintenance.asset and the whole thing is in the Inspector
/// (drawn by GameMaintenanceEditor): the game switches, a register of everything the team maintains, a health check of the project and the usual chores.
/// The register is what this file stores. Every entry has a name, what kind of thing it is, whether it is still in use, a note and the day it last changed.
/// Entries are added, edited, archived and deleted from the Inspector. Archiving is the normal way to retire something: the entry stays as a record of what was
/// once in the game, which is why the register is kept in the project and not thrown away. Deleting is for entries made by mistake.
/// Nothing here changes the game while it is running; it is a tool for the team, and the switches it flips are written into GameFeatures.cs.
/// </summary>
[CreateAssetMenu(fileName = "Game Maintenance", menuName = "Lakbay Salita/Game Maintenance", order = 0)]
public class GameMaintenance : ScriptableObject
{
    public enum Kind
    {
        Feature,        // something the player can use
        Content,        // words, levels, phrases, pictures
        Scene,
        Data,           // a JSON file or a database table
        Build,
        Issue           // something known to be wrong
    }

    public enum Status
    {
        Active,         // in the game now
        Planned,        // agreed, not built yet
        Paused,         // built but switched off
        Archived        // retired; kept as a record
    }

    [Serializable]
    public class Item
    {
        public string name = "New entry";
        public Kind kind = Kind.Feature;
        public Status status = Status.Planned;
        [TextArea(2, 5)] public string note = string.Empty;
        [Tooltip("Where it lives: a scene, a script, a JSON file or a database table.")]
        public string where = string.Empty;
        [Tooltip("Set by the Inspector whenever the entry is changed.")]
        public string updated = string.Empty;
    }

    [Tooltip("Everything the team maintains: features, content, scenes, data files, builds and known issues.")]
    public List<Item> register = new List<Item>();

    [Tooltip("A line about what was done last, so the next person knows where things stand.")]
    [TextArea(2, 6)]
    public string handover = string.Empty;

    public static string Today
    {
        get { return DateTime.Now.ToString("yyyy-MM-dd"); }
    }

    public Item Add(string itemName, Kind kind, Status status, string where, string note)
    {
        var item = new Item { name = itemName, kind = kind, status = status, where = where, note = note, updated = Today };
        register.Add(item);
        return item;
    }

    /// <summary>Retires an entry without losing the record of it.</summary>
    public void Archive(Item item)
    {
        if (item == null)
        {
            return;
        }
        item.status = Status.Archived;
        item.updated = Today;
    }

    public void Remove(Item item)
    {
        register.Remove(item);
    }

    public int CountOf(Status status)
    {
        int n = 0;
        foreach (Item item in register)
        {
            if (item.status == status) n++;
        }
        return n;
    }

    /// <summary>The entries the team still has to act on: everything that is not Active and not Archived.</summary>
    public List<Item> Outstanding()
    {
        var list = new List<Item>();
        foreach (Item item in register)
        {
            if (item.status == Status.Planned || item.status == Status.Paused)
            {
                list.Add(item);
            }
        }
        return list;
    }
}
