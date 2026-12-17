"""Offline validation and reference round-trip of the supplied LMS exam DOCX (text profile)."""
from collections import Counter
from dataclasses import dataclass, field
from hashlib import sha256
from io import BytesIO
from pathlib import Path
import argparse
import json
import re
from zipfile import ZipFile, BadZipFile

from lxml import etree as E

NS = 'http://schemas.openxmlformats.org/wordprocessingml/2006/main'
W = '{' + NS + '}'
PART = 'word/document.xml'
REFERENCE_SHA = 'ea293a179b8c68e2638a345b77d80238d9df113771f84caae6829f572aa08b45'
MAX_PACKAGE, MAX_XML = 12 * 1024**2, 6 * 1024**2
ROWS_START = ((5,), (5,), (1, 2, 1, 1), (1, 4))
ROWS_END = ((1, 4), (1, 4))
STEM_PLACEHOLDER = 'محل درج متن یا تنه سوال'
TITLE_PLACEHOLDER = 'محل درج نام درس یا آزمون'
OPTION_PLACEHOLDERS = ('محل درج گزینه اول (گزینه صحیح را با زدن علامت * در خانه سمت راست شماره گزینه مشخص نمایید)',
                       'محل درج گزینه دوم', 'محل درج گزینه سوم', 'محل درج گزینه چهارم')
NUMBERS = str.maketrans('۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩', '01234567890123456789')


def xml(data):
    root = E.fromstring(data, E.XMLParser(resolve_entities=False, load_dtd=False, no_network=True))
    if root.getroottree().docinfo.doctype:
        raise ValueError('XML با DTD مجاز نیست.')
    return root


def raw(e):
    return ''.join(el.text or '' for el in e.iter(W+'t'))


def norm(s):  # For comparing structural labels only; never used to rewrite authored text.
    return ' '.join(s.translate(str.maketrans('يك', 'یک')).replace('\u200c', ' ').split())


def content(cell):
    for child in cell:
        if child.tag == W+'tcPr':
            continue
        if child.tag != W+'p':
            raise ValueError('ساختار محتوای سلول در نمای متنی پشتیبانی نمی‌شود.')
        for el in child:
            if el.tag == W+'pPr':
                continue
            if el.tag != W+'r' or any(r.tag not in {W+x for x in ('t','br','cr','tab','rPr','lastRenderedPageBreak')} for r in el):
                raise ValueError('محتوای غیرمتنی یا پیچیده؛ بدون حذف محتوا به بازبینی ارجاع شود.')
            if any(r.tag == W+'br' and r.get(W+'type') not in (None, 'textWrapping') for r in el):
                raise ValueError('شکست صریح صفحه داخل متن سؤال پشتیبانی نشده است.')
    def paragraph(p):
        return ''.join((r.text or '') if r.tag == W+'t' else '\t' if r.tag == W+'tab' else '\n' if r.tag in {W+'br',W+'cr'} else ''
                       for run in p.findall(W+'r') for r in run)
    return '\n'.join(paragraph(p) for p in cell.findall(W+'p')).strip()


def integer(s):
    s = s.translate(NUMBERS).strip()
    if not re.fullmatch(r'[0-9]{1,9}', s) or int(s) == 0:
        raise ValueError('شماره یا زمان باید عدد صحیحِ مثبت باشد.')
    return int(s)


def body_from(data):
    if not data or len(data) > MAX_PACKAGE:
        raise ValueError('اندازهٔ بسته نامعتبر است.')
    with ZipFile(BytesIO(data)) as z:
        items = z.infolist()
        if len(items) > 400 or len({i.filename for i in items}) != len(items) or sum(i.file_size for i in items) > 32 * 1024**2:
            raise ValueError('ساختار یا اندازهٔ داخلی بسته نامعتبر است.')
        if z.getinfo(PART).file_size > MAX_XML or z.getinfo('[Content_Types].xml').file_size > 256 * 1024:
            raise ValueError('اندازهٔ XML ورودی بیش از حد است.')
        types = xml(z.read('[Content_Types].xml'))
        if not any(i.get('PartName') == '/' + PART and i.get('ContentType') == 'application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml' for i in types):
            raise ValueError('بستهٔ Word بدون ماکرو مورد انتظار است.')
        root = xml(z.read(PART))
    body = root.find(W+'body')
    if root.tag != W+'document' or body is None:
        raise ValueError('بدنهٔ سند Word پیدا نشد.')
    return root, body


@dataclass(frozen=True, repr=False)
class Question:
    number: int
    title: str | None
    seconds: int | None
    scenario: str | None
    stem: str
    slots: tuple[str | None, ...]
    correct: int
    source: str | None
    explanation: str | None


@dataclass
class Result:
    rows: list[dict] = field(default_factory=list)
    questions: list[Question] = field(default_factory=list, repr=False)
    tables: list = field(default_factory=list, repr=False)
    general: list[str] = field(default_factory=list)

    def report(self):
        return {'counts': dict(Counter(r['status'] for r in self.rows)), 'issues': self.general, 'tables': self.rows}


def parse(t):
    direction = t.find(f'{W}tblPr/{W}bidiVisual')
    if direction is None or direction.get(W+'val', '1') not in ('1','true','on'):
        raise ValueError('جهت جدول مطابق نمونهٔ راست‌به‌چپ نیست.')
    if any(child.tag not in {W+x for x in ('tblPr','tblGrid','tr')} for child in t):
        raise ValueError('عنصر غیرمنتظره در جدول وجود دارد.')
    rows = []
    layout = []
    for r in t.findall(W+'tr'):
        if any(child.tag not in {W+x for x in ('trPr','tblPrEx','tc')} for child in r):
            raise ValueError('ساختار ردیف نامعتبر است.')
        if any(r.find(f'{W}trPr/{W}{x}') is not None for x in ('gridBefore','gridAfter')):
            raise ValueError('ستون ابتدا یا انتهای ردیف حذف شده است.')
        cells = r.findall(W+'tc')
        spans = []
        for c in cells:
            if any(c.find(f'{W}tcPr/{W}{x}') is not None for x in ('vMerge','hMerge')):
                raise ValueError('ادغام غیرمنتظرهٔ خانه‌ها.')
            span = c.find(f'{W}tcPr/{W}gridSpan')
            spans.append(1 if span is None else integer(span.get(W+'val','')))
        rows.append(cells)
        layout.append(tuple(spans))
    if len(rows) < 10 or tuple(layout[:4]) != ROWS_START or tuple(layout[-2:]) != ROWS_END or any(x != (1,1,3) for x in layout[4:-2]):
        raise ValueError('خانه‌ها یا ردیف‌های جدول با قالب تطابق ندارند؛ احتمال اتصال دو جدول.')
    if not norm(raw(rows[0][0])).startswith('متن سناریو برای سوالات') or not norm(raw(rows[2][2])).startswith('زمان سوال') or norm(raw(rows[-2][0])) != 'منبع:' or norm(raw(rows[-1][0])) != 'توضیح:':
        raise ValueError('برچسب ساختاری جدول نامعتبر است.')
    if content(rows[2][0]):
        raise ValueError('خانهٔ خالی کنار عنوان تغییر کرده است.')
    number = integer(content(rows[3][0]))
    title = content(rows[2][1]); scenario = content(rows[1][0]); time = content(rows[2][3]); stem = content(rows[3][1]); source = content(rows[-2][1]); explanation = content(rows[-1][1]);
    if norm(title) == TITLE_PLACEHOLDER:
        title = ''
    options, keys = [], []
    for idx, (mark, num, value) in enumerate(rows[4:-2], 1):
        if integer(content(num)) != idx:
            raise ValueError('شمارهٔ گزینه‌ها باید بدون تکرار و به ترتیب باشد.')
        option = content(value)
        if idx <= 4 and norm(option) == OPTION_PLACEHOLDERS[idx-1]:
            option = ''
        options.append(option or None)
        flag = content(mark)
        if flag == '*':
            keys.append(idx)
        elif flag:
            raise ValueError('در خانهٔ کلید فقط ستارهٔ * یا خانهٔ خالی پذیرفته می‌شود.')
    if norm(stem) == STEM_PLACEHOLDER:
        stem = ''
    if not (stem or title or scenario or time or source or explanation or keys or any(options)):
        return number, None
    if not stem or sum(o is not None for o in options) < 2 or len(keys) != 1 or not options[keys[0]-1]:
        raise ValueError('تنه، دست‌کم دو گزینه و دقیقاً یک کلید روی گزینهٔ غیرخالی لازم است.')
    return number, Question(number, title or None, integer(time) if time else None, scenario or None, stem, tuple(options), keys[0], source or None, explanation or None)


def inspect(body):
    result = Result()
    ids = set(); found_gap = True; block_unexpected = False
    for node in body:
        if node.tag == W+'p':
            if not raw(node).strip() and all(e.tag in {W+x for x in ('p','pPr','r','rPr','br','cr','lastRenderedPageBreak','t','pStyle','spacing','sz','szCs','rFonts','rtl','bidi','lang','jc','ind','keepNext','keepLines','tab','tabs')} or e.tag == W+'proofErr' for e in node):
                # A blank top-level paragraph separates two question tables.
                found_gap = True
            continue
        if node.tag != W+'tbl':
            if node.tag != W+'sectPr':
                block_unexpected = True
            continue
        ordinal = len(result.rows)+1
        row = {'table': ordinal}
        if not found_gap:
            result.general.append(f'پیش از جدول {ordinal} پاراگراف خالی جداکننده وجود ندارد.')
        found_gap = False
        try:
            num, q = parse(node)
            row['question'] = num
            if num in ids:
                raise ValueError('شمارهٔ سؤال تکراری است.')
            ids.add(num)
            if q is None:
                row['status'] = 'placeholder'
            else:
                result.questions.append(q)
                result.tables.append(node)
                row['status'] = 'valid'
                if q.title is None:
                    row['notice'] = 'عنوان درس/آزمون در این جدول تعیین نشده است.'
        except ValueError as ex:
            row.update(status='invalid', issue=str(ex))
        result.rows.append(row)
    if not result.rows:
        result.general.append('هیچ جدول سؤال پیدا نشد.')
    if block_unexpected:
        result.general.append('بلوک خارج از الگو در بدنهٔ سند؛ بازبینی لازم است.')
    return result


def reference_roundtrip(data):
    """Drop unused placeholders only. Not an export of an edited or approved exam."""
    if sha256(data).hexdigest() != REFERENCE_SHA:
        raise ValueError('بازصدور آزمایشی فقط روی نسخهٔ باینری احرازشدهٔ نمونه مجاز است.')
    root, body = body_from(data)
    result = inspect(body)
    if result.general or not result.questions or any(r['status']=='invalid' for r in result.rows):
        raise ValueError('فایل دارای خطای ساختاری است.')
    # On this pinned fixture the 26 unused tables follow every completed table.
    # Keep all original top-level nodes through question 40 (including inter-table paragraphs).
    last = body.index(result.tables[-1]);
    if any(row['status'] == 'placeholder' for row in result.rows[:len(result.questions)]):
        raise ValueError('قالب احرازشده دیگر با ردیف‌های انتهایی تطابق ندارد.')
    for element in list(body)[last+1:]:
        if element.tag != W+'sectPr':
            body.remove(element)
    new_xml = E.tostring(root, encoding='UTF-8', xml_declaration=True, standalone=True)
    out = BytesIO()
    with ZipFile(BytesIO(data)) as src, ZipFile(out, 'w') as dst:
        for i in src.infolist():
            dst.writestr(i, new_xml if i.filename == PART else src.read(i))
    output = out.getvalue()
    _, restored = body_from(output)
    check = inspect(restored)
    if check.general or len(check.rows) != len(result.questions) or check.questions != result.questions:
        raise ValueError('بازخوانی فایل آزمون ناموفق بود.')
    return output


def main():
    parser = argparse.ArgumentParser(description='بازبینی محلی قالب آزمون؛ بدون ثبت در LMS')
    parser.add_argument('docx', type=Path)
    parser.add_argument('--reference-roundtrip', type=Path, metavar='OUT_DOCX', help='فقط نسخهٔ احرازشده؛ خروجی دارای کلید آزمون است و باید خصوصی بماند.')
    args = parser.parse_args()
    try:
        if args.docx.suffix.lower() != '.docx' or args.docx.stat().st_size > MAX_PACKAGE:
            raise ValueError('ورودی باید DOCX با حجم مجاز باشد.')
        data = args.docx.read_bytes()
        result = inspect(body_from(data)[1]); print(json.dumps(result.report(), ensure_ascii=False, indent=2))
        if result.general or any(r['status']=='invalid' for r in result.rows):
            return 2
        if args.reference_roundtrip:
            if args.reference_roundtrip.suffix.lower() != '.docx':
                raise ValueError('پسوند خروجی باید DOCX باشد.')
            new = reference_roundtrip(data)
            # Never overwrite an existing document. Private permissions on POSIX.
            import os
            with os.fdopen(os.open(args.reference_roundtrip, os.O_CREAT | os.O_EXCL | os.O_WRONLY, 0o600), 'wb') as f:
                f.write(new)
        return 0
    except (OSError, KeyError, ValueError, BadZipFile, E.XMLSyntaxError, NotImplementedError) as error:
        raise SystemExit(str(error)) from None


if __name__ == '__main__':
    raise SystemExit(main())
