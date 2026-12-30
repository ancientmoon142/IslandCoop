// SPDX-License-Identifier: GPL-3.0-only
using Island;
using System.Text;

public static partial class Tests
{
    // Both implementations must accept each other's request and response bytes.
    // check_content.py connects the workers with in-memory pipes only. Never put
    // frame contents in a diagnostic, log, artifact or persistent fixture.
    static async Task CatalogueTeam(string operation)
    {
        if (operation is not ("send" or "host" or "receive") ||
            !Console.IsInputRedirected || !Console.IsOutputRedirected)
            throw new InvalidOperationException("Use tools/check_content.py");
        using var input = new BufferedStream(Console.OpenStandardInput(), 65536);
        using var output = new BufferedStream(Console.OpenStandardOutput(), 65536);
        using var reader = new BinaryReader(input, Encoding.ASCII, true);
        int size = reader.ReadInt32();
        if (size is <= 0 or > 32 * 1024 * 1024) throw new InvalidDataException("Bad fixture length");
        byte[] bytes = reader.ReadBytes(size);
        if (bytes.Length != size) throw new EndOfStreamException();
        LoadCatalogue(Encoding.ASCII.GetString(bytes));

        // Use repeatable identifiers for comparing separate test processes.
        Guid Key(int i) => new(1000000 + i, 1, 2, new byte[8]);
        var game = new Game();
        var goals = new List<Goal>();
        GameManager.CurrentPlayerCharacter = GameManager.CurrentGamemode.PlayableCharacters[0];
        foreach (bool chinese in new[] { false, true })
        {
            game.UseLocalized = chinese;
            if (game.Read(Job.Work, 0, false) == null) throw new InvalidDataException("Missing character");
            foreach (var section in new[] { Shelf.Cards, Shelf.Almanac, Shelf.Notes })
            foreach (var row in Rows(game, section))
            {
                int n = goals.Count;
                goals.Add(new Goal(Key(10 + n), (Intent)(n % 5), row.Topic, row.Title, 1 + n % 99, row.Card));
            }
        }

        var jobs = new[] { Job.Explore, Job.Farm, Job.Build, Job.Fish };
        var roles = new[] { Survivor.Hunter, Survivor.Farmer, Survivor.Tourist, Survivor.Custom };
        Reading Player(int n)
        {
            int seat = n % 4;
            return new Reading("player" + seat, "队员" + seat, "island", "岛屿", n / 4, 96, 4, jobs[seat], seat, true,
                Call: (Signal)(n % 7), Role: new RoleInfo(roles[seat], seat + 1, seat - 2, false, n / 4 / 384 + 1),
                Target: n < goals.Count ? goals[n] : null);
        }

        Room room = null;
        int checkedGoals = 0;
        for (int p = 0; p < goals.Count; p += 4)
        {
            var turn = Enumerable.Range(p, 4).Select(Player).ToArray();
            if (operation == "send")
            {
                for (int i = 0; i < 4; ++i)
                {
                    Room.Check(turn[i]);
                    await Wire.Write(output, new Request(Wire.Version, "000000", Key(i), turn[i]), default);
                }
            }
            else if (operation == "host")
            {
                View view = null;
                for (int i = 0; i < 4; ++i)
                {
                    var request = await Wire.Read<Request>(input, default);
                    if (request != new Request(Wire.Version, "000000", Key(i), turn[i]))
                        throw new InvalidDataException("Request mismatch at row " + (p + i));
                    room ??= new Room(Key(0), request.Data, p);
                    view = room.Step(request.Key, request.Data, p + i);
                    Wire.Validate(view);
                }
                await Wire.Write(output, new Answer(null, view), default);
            }
            else
            {
                var response = await Wire.Read<Answer>(input, default);
                var view = response.View;
                Wire.Validate(view);
                if (response.Error != null || view.Members.Length != 4 || view.Frontier != p / 4 || view.Confirmed != p / 4)
                    throw new InvalidDataException("Team time mismatch");
                for (int i = 0; i < 4; ++i)
                {
                    var member = view.Members.Single(m => m.Slot == i + 1);
                    var r = turn[i];
                    if (!member.Online || !member.Nearby || member.Who != r.Who || member.Target != r.Target ||
                        member.Role != r.Role || member.Job != r.Job || member.Call != r.Call || member.Left != r.Left)
                        throw new InvalidDataException("Response mismatch at row " + (p + i));
                    if (member.Target != null) ++checkedGoals;
                }
            }
        }
        if (input.ReadByte() != -1) throw new InvalidDataException("Trailing team input");
        if (operation == "receive")
        {
            if (checkedGoals != goals.Count || checkedGoals == 0) throw new InvalidDataException("Incomplete team test");
            Console.WriteLine("CROSS_PASS goals=" + checkedGoals + " rounds=" + ((checkedGoals + 3) / 4));
        }
    }
}
