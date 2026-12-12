using UnityEngine;

// Lugares al aire libre dentro del edificio donde el humo no se acumula ni daña:
// el balcón del piso 1 (extremo oeste) y la escalera exterior de emergencia (extremo este).
public static class ZonaAireLibre
{
    public static bool Contiene(Vector3 p)
    {
        bool balcon = p.x < -19.2f && p.y > 3.0f && p.y < 6.9f;
        bool escaleraExterior = p.x > 24.15f;
        return balcon || escaleraExterior;
    }
}
