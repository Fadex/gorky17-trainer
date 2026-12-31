using System;

namespace Gorky17Trainer
{
    // Enemies lose one turn to a stun, or to being frozen, instead of two.
    //
    // The dart gun, shocker, stun grenade and Medusa's breath all call the same routine, which sets
    // the "turns left" counter to 2 (3 during the enemy phase) whatever the weapon's script says.
    // The replacement has the same length and keeps those numbers for heroes:
    // Needle, Stinger, Guard and Schizo stun the party through the same code.
    //
    // Freezing (nitrogen thrower) has its own counter, set the same way a little earlier in that routine.
    internal sealed class StunFeature : IFeature
    {
        private static readonly byte[] FreezeCode =
        {
            0x89, 0x9E, 0xDC, 0x48, 0x02, 0x00, // mov [esi+248DCh], ebx    ; ebx = 0: no longer burning
            0x89, 0x9E, 0xEC, 0x48, 0x02, 0x00, // mov [esi+248ECh], ebx    ; nor doused with fuel
            0xC7, 0x86, 0x64, 0x32, 0x00, 0x00, 0x64, 0x00, 0x00, 0x00,     // mov dword [esi+3264h], 100
            0x8B, 0x06,                         // mov eax, [esi]
            0x8B, 0xCE,                         // mov ecx, esi
            0xFF, 0x50, 0x64,                   // call [eax+64h]           ; 1 = hero, 0 = enemy
            0x3B, 0x1D, 0x00, 0x00, 0x00, 0x00, // cmp ebx, [enemyPhase]
            0x83, 0xD0, 0x01,                   // adc eax, 1
            0x89, 0x86, 0xE0, 0x48, 0x02, 0x00, // mov [esi+248E0h], eax    ; turns left
            0x8B, 0x86, 0xB0, 0x48, 0x02, 0x00, // mov eax, [esi+248B0h]
            0x5F                                // pop edi
        };

        private static readonly byte[] StunCode =
        {
            0x8B, 0x06,                         // mov eax, [esi]           ; esi = target
            0x8B, 0xCE,                         // mov ecx, esi
            0xFF, 0x50, 0x64,                   // call [eax+64h]           ; 1 = hero, 0 = enemy
            0x3B, 0x1D, 0x00, 0x00, 0x00, 0x00, // cmp ebx, [enemyPhase]    ; ebx = 0, carry = enemy phase
            0x83, 0xD0, 0x01,                   // adc eax, 1
            0x89, 0x86, 0xF4, 0x48, 0x02, 0x00, // mov [esi+248F4h], eax    ; turns left
            0x8B, 0x86, 0xB0, 0x48, 0x02, 0x00  // mov eax, [esi+248B0h]    ; as the original code leaves it
        };

        public void Apply(GameData data, Profile profile)
        {
            if (profile.ShortStun) data.Exe.Write(data.Exe.Version.Stun, For(data.Exe.Version, StunCode));
            if (profile.ShortFreeze) data.Exe.Write(data.Exe.Version.Freeze, For(data.Exe.Version, FreezeCode));
            if (data.OpenGorky != null && (profile.ShortStun || profile.ShortFreeze))
                data.OpenGorky.ShortenStuns(profile.ShortStun, profile.ShortFreeze);
        }

        // The code with this version's address of enemyPhase, which follows "3B 1D"
        private static byte[] For(ExeVersion version, byte[] code)
        {
            var result = (byte[])code.Clone();
            for (int i = 0; i < code.Length - 5; i++)
                if (code[i] == 0x3B && code[i + 1] == 0x1D) BitConverter.GetBytes(version.EnemyPhase).CopyTo(result, i + 2);
            return result;
        }
    }
}
