using UnityEngine;

public class Target : MonoBehaviour
{
    public int health = 50;

    void TakeDamage(int amount)
    {
        health -= amount;
        if (health <= 0) Destroy(gameObject);
    }
}
