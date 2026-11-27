import "./editor.css";
import { Editor } from "@tiptap/core";
import StarterKit from "@tiptap/starter-kit";
import Image from "@tiptap/extension-image";
import { TableKit } from "@tiptap/extension-table";

// Turns every <textarea data-rich-text> into a TipTap editor. The textarea stays in the form
// (hidden) and always holds the current HTML, so the form posts normally and works without JS.
// The server sanitizes the HTML again on save: this editor is a convenience, not the security boundary.

const inTable = (editor) => editor.isActive("table");

const buttons = [
  {
    label: "B",
    title: "Bold",
    run: (c) => c.toggleBold(),
    active: (e) => e.isActive("bold"),
  },
  {
    label: "I",
    title: "Italic",
    run: (c) => c.toggleItalic(),
    active: (e) => e.isActive("italic"),
  },
  {
    label: "U",
    title: "Underline",
    run: (c) => c.toggleUnderline(),
    active: (e) => e.isActive("underline"),
  },
  {
    label: "H2",
    title: "Heading 2",
    run: (c) => c.toggleHeading({ level: 2 }),
    active: (e) => e.isActive("heading", { level: 2 }),
  },
  {
    label: "H3",
    title: "Heading 3",
    run: (c) => c.toggleHeading({ level: 3 }),
    active: (e) => e.isActive("heading", { level: 3 }),
  },
  {
    label: "• List",
    title: "Bulleted list",
    run: (c) => c.toggleBulletList(),
    active: (e) => e.isActive("bulletList"),
  },
  {
    label: "1. List",
    title: "Numbered list",
    run: (c) => c.toggleOrderedList(),
    active: (e) => e.isActive("orderedList"),
  },
  {
    label: "Quote",
    title: "Quote",
    run: (c) => c.toggleBlockquote(),
    active: (e) => e.isActive("blockquote"),
  },
  {
    label: "Code",
    title: "Code block",
    run: (c) => c.toggleCodeBlock(),
    active: (e) => e.isActive("codeBlock"),
  },
  {
    label: "Link",
    title: "Add or remove a link",
    run: setLink,
    active: (e) => e.isActive("link"),
  },
  { label: "Image", title: "Insert an image by URL", run: insertImage },
  {
    label: "Table",
    title: "Insert a table",
    run: (c) => c.insertTable({ rows: 3, cols: 3, withHeaderRow: true }),
  },
  {
    label: "+Row",
    title: "Add a row below",
    run: (c) => c.addRowAfter(),
    enabled: inTable,
  },
  {
    label: "+Col",
    title: "Add a column to the right",
    run: (c) => c.addColumnAfter(),
    enabled: inTable,
  },
  {
    label: "−Row",
    title: "Delete this row",
    run: (c) => c.deleteRow(),
    enabled: inTable,
  },
  {
    label: "−Col",
    title: "Delete this column",
    run: (c) => c.deleteColumn(),
    enabled: inTable,
  },
  {
    label: "×Table",
    title: "Delete the table",
    run: (c) => c.deleteTable(),
    enabled: inTable,
  },
  {
    label: "↶",
    title: "Undo",
    run: (c) => c.undo(),
    enabled: (e) => e.can().undo(),
  },
  {
    label: "↷",
    title: "Redo",
    run: (c) => c.redo(),
    enabled: (e) => e.can().redo(),
  },
];

function setLink(chain, editor) {
  const current = editor.getAttributes("link").href ?? "";
  const href = window.prompt(
    "Link URL (leave empty to remove the link)",
    current,
  );
  if (href === null) return chain; // cancelled
  return href.trim() === ""
    ? chain.extendMarkRange("link").unsetLink()
    : chain.extendMarkRange("link").setLink({ href: href.trim() });
}

function insertImage(chain) {
  const src = window.prompt("Image URL (https://…)");
  if (!src) return chain;
  const alt =
    window.prompt(
      "Describe the image for screen readers and Google (alt text)",
    ) ?? "";
  return chain.setImage({ src: src.trim(), alt: alt.trim() });
}

function mount(textarea) {
  const wrapper = document.createElement("div");
  wrapper.className = "rich-text";
  const toolbar = document.createElement("div");
  toolbar.className = "rich-text-toolbar";
  toolbar.setAttribute("role", "toolbar");
  toolbar.setAttribute("aria-label", "Formatting");
  const surface = document.createElement("div");
  wrapper.append(toolbar, surface);
  textarea.after(wrapper);
  textarea.hidden = true;

  const editor = new Editor({
    element: surface,
    // TipTap would add its base CSS as an inline <style>, which the CSP (style-src 'self') blocks: editor.css has it.
    injectCSS: false,
    content: textarea.value,
    extensions: [
      StarterKit.configure({
        heading: { levels: [2, 3, 4] }, // the page title is the only <h1>
        link: {
          openOnClick: false,
          defaultProtocol: "https",
          HTMLAttributes: { target: null, rel: null }, // the sanitizer strips them anyway
        },
      }),
      Image,
      TableKit,
    ],
    editorProps: {
      attributes: {
        class: "prose max-w-none rich-text-content",
        "aria-label": textarea.dataset.label ?? textarea.name,
        "aria-multiline": "true",
        role: "textbox",
      },
    },
    onUpdate: ({ editor }) => {
      textarea.value = editor.isEmpty ? "" : editor.getHTML();
    },
    onTransaction: ({ editor }) => refresh(editor),
  });

  const elements = buttons.map((button) => {
    const el = document.createElement("button");
    el.type = "button";
    el.className = "btn btn-ghost btn-xs";
    el.textContent = button.label;
    el.title = button.title;
    el.setAttribute("aria-label", button.title);
    // Keep the focus (and the selection) in the editor while a button is pressed.
    el.addEventListener("mousedown", (event) => event.preventDefault());
    el.addEventListener("click", () => {
      button.run(editor.chain().focus(), editor).run();
    });
    toolbar.append(el);
    return { button, el };
  });

  function refresh(editor) {
    for (const { button, el } of elements) {
      if (button.active) {
        const on = button.active(editor);
        el.classList.toggle("btn-active", on);
        el.setAttribute("aria-pressed", String(on));
      }
      if (button.enabled) el.disabled = !button.enabled(editor);
    }
  }

  refresh(editor);
}

document.querySelectorAll("textarea[data-rich-text]").forEach(mount);
