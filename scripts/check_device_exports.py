"""Offline acceptance in Edge on Windows using exports from the installed preview."""
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import ZipFile
import subprocess
import sys
import imageio_ffmpeg
from PIL import Image
from playwright.sync_api import sync_playwright, expect


def check_shop(page, root):
    for edition in ('v1', 'v2'):
        folder = root / edition
        folder.mkdir()
        with ZipFile(root / (edition+'.zip')) as package:
            assert set(package.namelist()) == {'index.html','README.txt','test.cjs'}
            (folder/'index.html').write_bytes(package.read('index.html'))
        page.goto((folder/'index.html').as_uri())
        if edition == 'v1':
            assert page.locator('#plan').is_hidden()
            page.fill('#model','هاتف تجريبي')
            page.fill('#count','3')
            page.fill('#price','١٠٫٠١')
            page.click('#stock button')
            page.fill('#buyer','مشتري تجريبي')
            page.fill('#paid','1')
            page.click('#sell button')
            page.reload()
            expect(page.locator('#owed')).to_have_text('9.01')
            with page.expect_download() as download:
                page.click('#backup')
            download.value.save_as(root/'shop.json')
        else:
            assert page.locator('#plan').is_visible()
            expect(page.locator('#total')).to_have_text('0.00')
            rejected=[]
            def reject(dialog):
                dialog.dismiss()
                rejected.append(True)
            page.once('dialog',reject)
            page.set_input_files('#file',root/'shop.json')
            for _ in range(100):
                if rejected:
                    break
                page.wait_for_timeout(50)
            assert rejected
            expect(page.locator('#total')).to_have_text('0.00')
            page.once('dialog',lambda d:d.accept())
            page.set_input_files('#file',root/'shop.json')
            expect(page.locator('#owed')).to_have_text('9.01')
            page.fill('#buyer','مشتري ثان')
            page.fill('#paid','0')
            page.fill('#months','3')
            page.click('#sell button')
            expect(page.locator('#schedule')).to_contain_text('3.34')
            page.fill('#amount','3.34')
            page.click('#pay button')
            page.reload()
            expect(page.locator('#owed')).to_have_text('15.68')
    page.goto((root/'v1'/'index.html').as_uri())
    expect(page.locator('#owed')).to_have_text('9.01')
    expect(page.locator('#total')).to_have_text('10.01')
    print('PASS shop sale, reload, backup, decline, migration, instalments and payment')


def check_video(page, root):
    page.goto((root/'advert.html').as_uri())
    expect(page.locator('#a')).to_have_value('رحلة على البحر')
    assert page.evaluate('typeof VideoEncoder') == 'function'
    files = []
    for i,color in enumerate(('teal','navy','maroon')):
        path=root/f'fixture{i}.png'
        Image.new('RGB',(512,512),color).save(path)
        files.append(path)
    page.set_input_files('#photos',files)
    page.click('#run')
    page.click('#stop')
    expect(page.locator('#status')).to_contain_text('أُلغي')
    page.click('#run')
    page.wait_for_selector('#run:enabled',timeout=120000)
    assert page.is_visible('#save'),page.inner_text('#status')
    with page.expect_download() as d:
        page.click('#save')
    path=root/'advert.mp4'
    d.value.save_as(path)
    cmd=[imageio_ffmpeg.get_ffmpeg_exe(),'-v','error','-xerror','-i',str(path)]
    samples=subprocess.check_output(cmd+['-vn','-ar','8000','-ac','1','-f','u8','-'])
    assert abs(len(samples)-240000)<800
    for i in range(3):
        span=samples[80000*i+16000:80000*i+64000]
        assert max(span)-min(span)>5
    frames=subprocess.check_output(cmd+['-an','-vf','scale=4:4','-fps_mode','passthrough','-pix_fmt','rgb24','-f','rawvideo','-'])
    assert len(frames)==720*48,len(frames)
    assert len({frames[i*48:i*48+48] for i in [120,360,600]})==3
    print('PASS cancel, export, decode 720 frames, 3 scenes and 30s audio')


def main(folder):
    with TemporaryDirectory() as temp, sync_playwright() as pw:
        root=Path(temp)
        for item in ['v1.zip','v2.zip','advert.html','images.html']:
            (root/item).write_bytes((folder/item).read_bytes())
        browser=pw.chromium.launch(channel='msedge',headless=True)
        ctx=browser.new_context(offline=True,viewport={'width':390,'height':844})
        page=ctx.new_page()
        errors,external=[],[]
        page.on('pageerror',lambda err:errors.append(err))
        page.on('request',lambda req:external.append(req.url.split(':')[0]) if req.url.startswith(('http:','https:')) else None)
        page.goto((root/'images.html').as_uri())
        assert page.is_disabled('#run')
        assert page.locator('option').count()==7
        page.check('input')
        assert page.is_enabled('#run')
        page.uncheck('input')
        assert page.is_disabled('#run')
        print('PASS image chooser, consent and withdrawal')
        check_shop(page,root)
        check_video(page,root)
        assert not external,external
        assert not errors,errors
        browser.close()
        print('PASS no external page requests')


if __name__=='__main__':
    main(Path(sys.argv[1]).resolve())
