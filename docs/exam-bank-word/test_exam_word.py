import os
import unittest
from io import BytesIO
from pathlib import Path
from zipfile import ZipFile
from copy import deepcopy
from lxml import etree as E

from exam_word import W, PART, body_from, inspect, reference_roundtrip, xml, parse


class LayoutTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        sample = os.environ.get('HUMS_SAMPLE_DOCX')
        if not sample:
            raise unittest.SkipTest('Set HUMS_SAMPLE_DOCX to the original supplied DOCX.')
        cls.sample = Path(sample).read_bytes()

    def setUp(self):
        _, self.body = body_from(self.sample)
        self.tables = self.body.findall(W+'tbl')
        self.rows = [r.findall(W+'tc') for r in self.tables[0].findall(W+'tr')]

    @staticmethod
    def set_cell(cell, value):
        for p in cell.findall(W+'p'):
            cell.remove(p)
        E.SubElement(E.SubElement(E.SubElement(cell,W+'p'),W+'r'),W+'t').text = value

    def test_fixture_partition_and_titles(self):
        result = inspect(self.body)
        self.assertFalse(result.general)
        self.assertEqual(result.report()['counts'], {'valid':40, 'placeholder':26})
        self.assertEqual([q.number for q in result.questions],list(range(1,41)))
        self.assertEqual([q.number for q in result.questions if q.title is None],list(range(32,41)))
        self.assertTrue(all(q.seconds is None and q.scenario is None and q.source is None and q.explanation is None
                            and len(q.slots)==4 and all(q.slots) for q in result.questions))
        self.assertEqual([result.questions[i-1].correct for i in (1,3,5,9,40)], [3,1,4,3,3])
        self.assertIn('References → Table of Contents', result.questions[1].slots[2])

    def test_export_has_same_package_parts_and_exact_question_xml(self):
        raw = reference_roundtrip(self.sample)
        with ZipFile(BytesIO(raw)) as a, ZipFile(BytesIO(self.sample)) as b:
            self.assertIsNone(a.testzip())
            self.assertEqual(a.namelist(),b.namelist())
            for name in a.namelist():
                if name != PART:
                    self.assertEqual(a.read(name),b.read(name))
        _, output = body_from(raw)
        self.assertEqual(len(output.findall(W+'tbl')),40)
        for src,dst in zip(self.tables,output.findall(W+'tbl')):
            self.assertEqual(E.tostring(src,method='c14n'), E.tostring(dst,method='c14n'))

    def test_bad_mark_does_not_become_new_key(self):
        self.set_cell(self.rows[4][0], '*')
        self.assertEqual(inspect(self.body).rows[0]['status'],'invalid')
        self.set_cell(self.rows[4][0], '')
        self.set_cell(self.rows[6][0], '')
        self.assertEqual(inspect(self.body).rows[0]['status'],'invalid')

    def test_no_star_in_text_or_placeholders_is_a_key(self):
        self.assertEqual(inspect(self.body).rows[-1]['status'],'placeholder')
        self.set_cell(self.rows[6][0], '')
        self.set_cell(self.rows[6][2], 'نمونه * موجود در متن')
        self.assertEqual(inspect(self.body).rows[0]['status'],'invalid')

    def test_non_four_counts_keep_number(self):
        self.set_cell(self.rows[7][2], '')
        _,q = parse(self.tables[0]); self.assertIsNone(q.slots[3]); self.assertEqual(q.correct,3)
        option_five = deepcopy(self.tables[0].findall(W+'tr')[7]); cells = option_five.findall(W+'tc')
        self.set_cell(self.rows[6][0], ''); self.set_cell(cells[0], '*')
        self.set_cell(cells[1], '۵'); self.set_cell(cells[2], 'گزینهٔ پنجم')
        self.tables[0].insert(self.tables[0].index(self.tables[0].findall(W+'tr')[8]), option_five)
        self.set_cell(self.rows[7][2], 'گزینهٔ چهارم')
        _,q = parse(self.tables[0]); self.assertEqual(q.correct,5)

    def test_optional_cells_and_nonzero_duration(self):
        for cell,value in zip((self.rows[1][0],self.rows[2][3],self.rows[-2][1],self.rows[-1][1]), ('سناریو','۹۵','منبع','توضیح')):
            self.set_cell(cell,value)
        _,q = parse(self.tables[0]); self.assertEqual((q.scenario,q.seconds,q.source,q.explanation),('سناریو',95,'منبع','توضیح'))
        self.set_cell(self.rows[2][3],'۰')
        self.assertEqual(inspect(self.body).rows[0]['status'],'invalid')

    def test_no_silent_join_or_duplicate(self):
        first, second = self.tables[:2]
        for gap in list(self.body)[self.body.index(first)+1:self.body.index(second)]:
            self.body.remove(gap)
        self.assertTrue(inspect(self.body).general)
        self.set_cell(second.findall(W+'tr')[3].findall(W+'tc')[0],'۱')
        self.assertEqual(inspect(self.body).rows[1]['status'],'invalid')
        for row in second.findall(W+'tr'):
            first.append(deepcopy(row))
        self.assertEqual(inspect(self.body).rows[0]['status'],'invalid')

    def test_unsupported_content_fails_visible(self):
        E.SubElement(self.rows[3][1].find(f'{W}p/{W}r'),W+'drawing')
        self.assertEqual(inspect(self.body).rows[0]['status'],'invalid')

    def test_dtd_rejected(self):
        with self.assertRaises(ValueError):
            xml(b'<!DOCTYPE x [<!ENTITY y "no">]><x>&y;</x>')

    def test_only_verified_bytes_can_roundtrip(self):
        with self.assertRaises(ValueError):
            reference_roundtrip(self.sample + b'not verified')


if __name__ == '__main__':
    unittest.main()
