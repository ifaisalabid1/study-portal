"""Writes the small sample PDFs that resources.csv names into ./pdfs (standard library only).

Run from anywhere:  python3 samples/demo/make-pdfs.py
"""

from pathlib import Path

PDFS = {
    "chemical-reactions-worksheet.pdf": ("Chemical Reactions - Worksheet", 2),
    "light-notes.pdf": ("Light - Reflection and Refraction - Notes", 3),
    "light-ncert-solutions.pdf": ("Light - NCERT Solutions", 2),
    "electricity-important-questions.pdf": ("Electricity - Important Questions", 1),
    "class-10-science-sample-paper-2025.pdf": (
        "Class 10 Science - Sample Paper 2025",
        4,
    ),
    "class-10-science-sample-paper-2025-answers.pdf": (
        "Class 10 Science - Sample Paper 2025 - Answers",
        2,
    ),
    "class-10-maths-pyq-2024.pdf": ("Class 10 Mathematics - Board Paper 2024", 3),
    "class-12-physics-syllabus.pdf": ("Class 12 Physics - Syllabus 2025-26", 1),
}


def escape(text: str) -> str:
    return text.replace("\\", "\\\\").replace("(", "\\(").replace(")", "\\)")


def make_pdf(title: str, pages: int) -> bytes:
    # Object 1 = catalog, 2 = page tree, 3 = font, then a (page, content) pair per page.
    objects: list[bytes] = []
    kids = " ".join(f"{4 + 2 * i} 0 R" for i in range(pages))
    objects.append(b"<< /Type /Catalog /Pages 2 0 R >>")
    objects.append(f"<< /Type /Pages /Kids [{kids}] /Count {pages} >>".encode())
    objects.append(b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>")
    for i in range(pages):
        lines = [
            f"BT /F1 22 Tf 60 760 Td ({escape(title)}) Tj ET",
            f"BT /F1 14 Tf 60 720 Td (Page {i + 1} of {pages}) Tj ET",
            "BT /F1 11 Tf 60 690 Td (Sample PDF generated for testing StudyPortal.) Tj ET",
            "0.85 0.9 1 rg 60 300 475 350 re f",  # a coloured block, so the thumbnail isn't blank
        ]
        stream = "\n".join(lines).encode()
        objects.append(
            f"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] "
            f"/Resources << /Font << /F1 3 0 R >> >> /Contents {5 + 2 * i} 0 R >>".encode()
        )
        objects.append(
            b"<< /Length %d >>\nstream\n" % len(stream) + stream + b"\nendstream"
        )

    out = bytearray(b"%PDF-1.4\n")
    offsets = []
    for number, body in enumerate(objects, start=1):
        offsets.append(len(out))
        out += b"%d 0 obj\n" % number + body + b"\nendobj\n"
    xref = len(out)
    out += b"xref\n0 %d\n0000000000 65535 f \n" % (len(objects) + 1)
    out += b"".join(b"%010d 00000 n \n" % o for o in offsets)
    out += b"trailer\n<< /Size %d /Root 1 0 R >>\nstartxref\n%d\n%%%%EOF\n" % (
        len(objects) + 1,
        xref,
    )
    return bytes(out)


def main() -> None:
    folder = Path(__file__).resolve().parent / "pdfs"
    folder.mkdir(exist_ok=True)
    for name, (title, pages) in PDFS.items():
        (folder / name).write_bytes(make_pdf(title, pages))
        print(f"wrote pdfs/{name} ({pages} page{'s' if pages > 1 else ''})")


if __name__ == "__main__":
    main()
