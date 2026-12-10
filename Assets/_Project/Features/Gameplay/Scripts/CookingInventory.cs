using System;
using UnityEngine;

/// <summary>Хранит находки вступления отдельно от их моделей и состояния плиты.</summary>
public sealed class CookingInventory : MonoBehaviour
{
    public bool FoundPot { get; private set; }
    public bool FoundSausage { get; private set; }
    public bool HasWater { get; private set; }
    public bool MealPlaced { get; private set; }
    public bool MealPrepared { get; private set; }
    public bool MealEaten { get; private set; }
    public event Action Changed;

    public bool Collect(bool pot)
    {
        if (pot ? FoundPot : FoundSausage)
            return false;
        if (pot)
            FoundPot = true;
        else
            FoundSausage = true;
        Changed?.Invoke();
        return true;
    }

    public void FillWater()
    {
        if (!FoundPot || MealPlaced || HasWater)
            return;
        HasWater = true;
        Changed?.Invoke();
    }

    public void PlaceMeal()
    {
        MealPlaced = true;
        Changed?.Invoke();
    }

    public void FinishCooking()
    {
        MealPrepared = true;
        Changed?.Invoke();
    }

    /// <summary>Восстанавливает готовый рецепт при смене этажа.</summary>
    public void RestorePrepared(bool withWater)
    {
        FoundPot = FoundSausage = MealPlaced = MealPrepared = true;
        HasWater = withWater;
        Changed?.Invoke();
    }

    /// <summary>Отмечает поедание готовой сосиски один раз за попытку.</summary>
    public void EatMeal()
    {
        if (!MealPrepared || MealEaten)
            return;

        MealEaten = true;
        Changed?.Invoke();
    }
}
