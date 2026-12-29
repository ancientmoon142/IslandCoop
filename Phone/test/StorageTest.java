// SPDX-License-Identifier: GPL-3.0-only
package local.island.coop;

import android.database.MatrixCursor;
import android.net.Uri;
import android.provider.DocumentsContract;
import android.provider.DocumentsContract.Document;
import java.io.IOException;

final class StorageTest {
    static String match(boolean repeat, boolean directory, String id, String name) throws IOException {
        String[] columns = {
                Document.COLUMN_DOCUMENT_ID, Document.COLUMN_DISPLAY_NAME, Document.COLUMN_MIME_TYPE};
        try (MatrixCursor c = new MatrixCursor(columns)) {
            c.addRow(new Object[] {Install.ROOT + "/Other", "Other", Document.MIME_TYPE_DIR});
            c.addRow(new Object[] {id, "Mods", Document.MIME_TYPE_DIR});
            if (repeat)
                c.addRow(new Object[] {id, "Mods", Document.MIME_TYPE_DIR});
            return LocalTree.select(c, Install.ROOT, name, directory);
        }
    }
    static void verify() throws Exception {
        Uri game = DocumentsContract.buildTreeDocumentUri(LocalTree.PROVIDER, Install.ROOT);
        if (!DocumentsContract.isTreeUri(game)
                || !Install.ROOT.equals(DocumentsContract.getTreeDocumentId(game)))
            throw new AssertionError("URI");
        new LocalTree(null, game);
        int blocked = 0;
        for (Uri bad : new Uri[] {null, DocumentsContract.buildTreeDocumentUri("test.example", Install.ROOT),
                     DocumentsContract.buildTreeDocumentUri(LocalTree.PROVIDER, "primary:Download"),
                     DocumentsContract.buildTreeDocumentUri(LocalTree.PROVIDER, "primary:MelonLoader/other"),
                     DocumentsContract.buildDocumentUri(LocalTree.PROVIDER, Install.ROOT)}) {
            try {
                new LocalTree(null, bad);
                throw new AssertionError("Wrong tree");
            } catch (IOException expected) {
                blocked++;
            }
        }
        if (blocked != 5)
            throw new AssertionError();
        System.out.println(
                "PASS Android URI contracts, local folder accepted and five incorrect URI cases rejected");
        String mods = Install.ROOT + "/Mods";
        if (!mods.equals(match(false, true, mods, "Mods")))
            throw new AssertionError();
        if (match(false, true, mods, "Unknown") != null)
            throw new AssertionError();
        try {
            match(false, false, mods, "Mods");
            throw new AssertionError("file != folder");
        } catch (IOException expected) {
        }
        try {
            match(true, true, mods, "Mods");
            throw new AssertionError("duplicated folder");
        } catch (IOException expected) {
        }
        try {
            match(false, true, Install.ROOT + "/other/Mods", "Mods");
            throw new AssertionError("wrong parent");
        } catch (IOException expected) {
        }
        try {
            match(false, true, mods, "mods");
            throw new AssertionError("wrong case");
        } catch (IOException expected) {
        }
        System.out.println("PASS Android directory columns, expected child, missing entry, type conflict and "
                           + "duplicates");
    }
}
