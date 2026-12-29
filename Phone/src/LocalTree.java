// SPDX-License-Identifier: GPL-3.0-only
package local.island.coop;

import android.content.ContentResolver;
import android.database.Cursor;
import android.net.Uri;
import android.provider.DocumentsContract;
import android.provider.DocumentsContract.Document;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;

final class LocalTree implements Install.Tree {
    static final String PROVIDER = "com.android.externalstorage.documents";
    private final Uri tree;
    private final ContentResolver files;
    LocalTree(ContentResolver resolver, Uri uri) throws IOException {
        Install.check(uri != null && "content".equals(uri.getScheme()) && PROVIDER.equals(uri.getAuthority())
                        && DocumentsContract.isTreeUri(uri),
                "请选择手机内部存储中的本地目录。");
        files = resolver;
        tree = uri;
        Install.root(this, DocumentsContract.getTreeDocumentId(uri));
    }
    private Uri doc(String path) {
        return DocumentsContract.buildDocumentUriUsingTree(tree, path);
    }
    private String require(Uri uri, String path) throws IOException {
        Install.check(uri != null && PROVIDER.equals(uri.getAuthority())
                        && path.equals(DocumentsContract.getDocumentId(uri)),
                "系统未使用预期文件名。为保护原文件，操作已停止。");
        return path;
    }
    public String find(String parent, String name, boolean directory) throws IOException {
        String[] cols = {
                Document.COLUMN_DOCUMENT_ID, Document.COLUMN_DISPLAY_NAME, Document.COLUMN_MIME_TYPE};
        Uri children = DocumentsContract.buildChildDocumentsUriUsingTree(tree, parent);
        try (Cursor c = files.query(children, cols, null, null, null)) {
            Install.check(c != null && !c.getExtras().getBoolean(DocumentsContract.EXTRA_LOADING, false),
                    "读取未完成，请稍后刷新。");
            return select(c, parent, name, directory);
        }
    }
    static String select(Cursor c, String parent, String name, boolean directory) throws IOException {
        String found = null;
        while (c.moveToNext()) {
            if (!name.equalsIgnoreCase(c.getString(1)))
                continue;
            Install.check(found == null && name.equals(c.getString(1))
                            && directory == Document.MIME_TYPE_DIR.equals(c.getString(2))
                            && (parent + "/" + name).equals(c.getString(0)),
                    "文件名冲突或目录类型不符。请人工核对。");
            found = c.getString(0);
        }
        return found;
    }
    public String create(String parent, String name, boolean directory) throws IOException {
        String type = directory ? Document.MIME_TYPE_DIR : "application/octet-stream";
        return require(DocumentsContract.createDocument(files, doc(parent), type, name), parent + "/" + name);
    }
    public String rename(String id, String name) throws IOException {
        return require(DocumentsContract.renameDocument(files, doc(id), name),
                id.substring(0, id.lastIndexOf('/') + 1) + name);
    }
    public InputStream read(String id) throws IOException {
        return files.openInputStream(doc(id));
    }
    public OutputStream write(String id) throws IOException {
        return files.openOutputStream(doc(id), "wt");
    }
}
