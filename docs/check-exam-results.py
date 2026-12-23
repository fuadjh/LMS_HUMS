"""Offline consistency checks; not a .NET compilation or SQL execution."""
from pathlib import Path
import re
from xml.etree import ElementTree as ET

root = Path(__file__).resolve().parents[1]
solution = root / 'ReusableAccess.slnx'
for node in ET.parse(solution).iter('Project'):
    project = root / node.attrib['Path']
    assert project.is_file(), project
    for ref in ET.parse(project).iter('ProjectReference'):
        assert (project.parent / ref.attrib['Include'].replace('\\', '/')).is_file()

src = root / 'src'
infra = src / 'ReusableAccess.Infrastructure'
migrations = infra / 'Persistence/Migrations'
new = '20261222150000_AddOnlineExamResults'
old_bank = (migrations / '20261217100000_AddExamBankFoundation.cs').read_text()
old_design = (migrations / '20261217113000_AddLmsExamDesigner.cs').read_text()
review = (root / 'ExamDesigner.review.sql').read_text()
assert '51048' not in old_design and '51048' not in review
assert not re.search(r'Drop(Table|Column)|DeleteData', old_design.split('protected override void Down')[0])
assert set(re.findall(r'CreateTable\(name: "(\w+)"', old_design)).isdisjoint(re.findall(r'CreateTable\(name: "(\w+)"', old_bank))
up, down = (migrations / (new + '.cs')).read_text().split('protected override void Down')
added = set(re.findall(r'AddColumn<\w+>\(name: "(\w+)"', up))
assert len(added) == 8 and added == set(re.findall(r'DropColumn\(name: "(\w+)"', down))
for name in added:
    assert f'[{name}]' in review
    assert f'"{name}"' in (migrations / 'AcademicExamResultsSchemaV14.cs').read_text()
    assert f'x.{name}' in (infra / 'Academics/ExamDesign/ExamDesignModel.cs').read_text()
for target in ['ApplicationDbContextModelSnapshot.cs', new + '.Designer.cs']:
    assert 'AcademicExamResultsSchemaV14.Build(modelBuilder)' in (migrations / target).read_text()
assert f'[Migration("{new}")]' in (migrations / (new + '.Designer.cs')).read_text()

endpoints = (src / 'ReusableAccess.Api/Academics/ExamDesignEndpoints.cs').read_text()
names = re.findall(r'WithName\("([^"]+)"\)', endpoints)
assert len(names) == len(set(names))
assert {'lms.examdesign.result', 'lms.examdesign.appeal', 'lms.examdesign.releasestatus',
        'lms.examdesign.releaseresults', 'lms.examdesign.replyappeal'}.issubset(names)
result_service = (infra / 'Academics/ExamDesign/LmsExamDesign.Results.cs').read_text()
assert 'x.StudentId == access.ActorId' in result_service and 'x.ResultsPublishedUtc <= now' in result_service
assert 'ExamKeys' not in result_service.split('private ExamDesignResult ResultView', 1)[1].split('public async', 1)[0]
print('PASS: solution references; additive migration/source/review wiring; exam results endpoints and personal result projection (static only).')
