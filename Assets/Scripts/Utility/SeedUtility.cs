public static class SeedUtility
{
    public const int MaxRandomSeed = 999999999;

    // A different, stable seed for each noise layer of the same world seed
    public static int Derive(int seed, int salt)
    {
        return Hash(seed, salt, 0x2545F491);
    }

    public static int Hash(int x, int z, int seed)
    {
        unchecked
        {
            uint hash = (uint)seed;
            hash ^= (uint)x * 0x27D4EB2Du;
            hash = (hash ^ (hash >> 15)) * 0x85EBCA6Bu;
            hash ^= (uint)z * 0x165667B1u;
            hash = (hash ^ (hash >> 13)) * 0xC2B2AE35u;
            hash ^= hash >> 16;

            return (int)hash;
        }
    }

    // Whole numbers between min and max, both included
    public static int HashRange(int x, int z, int seed, int min, int max)
    {
        if (max <= min)
        {
            return min;
        }

        uint range = (uint)(max - min + 1);

        return min + (int)((uint)Hash(x, z, seed) % range);
    }

    // Numbers are used as they are, any other text is hashed so words work as seeds too
    public static bool TryParse(string text, out int seed)
    {
        seed = 0;

        if (string.IsNullOrWhiteSpace(text) == true)
        {
            return false;
        }

        text = text.Trim();

        if (int.TryParse(text, out seed) == true)
        {
            return true;
        }

        unchecked
        {
            uint hash = 2166136261u;

            foreach (char character in text)
            {
                hash = (hash ^ character) * 16777619u;
            }

            seed = (int)(hash & 0x7FFFFFFF);
        }

        return true;
    }

    public static int CreateRandom()
    {
        return UnityEngine.Random.Range(0, MaxRandomSeed + 1);
    }
}
