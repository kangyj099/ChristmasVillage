using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>플레이어가 가진 아이템 목록. 화면은 모르고, 바뀌거나 쓰일 때 알리기만 한다.</summary>
public class Inventory : MonoBehaviour
{
    readonly List<ItemData> items = new();

    public event Action Changed;
    public event Action<ItemData> Added;
    public event Action<ItemData> Used;

    public IReadOnlyList<ItemData> Items => items;

    public bool Has(ItemData item) => items.Contains(item);

    public void Add(ItemData item)
    {
        items.Add(item);
        Changed?.Invoke();
        Added?.Invoke(item);
    }

    public void Use(ItemData item)
    {
        if (!items.Remove(item)) return;
        Changed?.Invoke();
        Used?.Invoke(item);
    }
}
