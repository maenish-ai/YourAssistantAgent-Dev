"""Run from the repository root with Pillow and Playwright. Offline responses only."""
from pathlib import Path
from playwright.sync_api import sync_playwright
from PIL import Image
import io
root=Path('cloud/app/src/device/assets/images.html')
page=root.read_text().replace('SCENE_INDEX','1')
docs="""> **Free · no signup · rate-limited.** The Classic API is kept stable for existing apps.
Free requests are anonymous and limited per IP address:
https://image.pollinations.ai/prompt/{your prompt}
| Images | One at a time, at least 45 seconds apart |
Beyond the limit you get **402 Payment Required**, with a `Retry-After` header
[Terms of Service](https://pollinations.ai/terms)
"""
images=[]
for i in (1,2,3):
 b=io.BytesIO()
 Image.new('RGB',(512,512),(i*65,50,30)).save(b,'JPEG')
 images.append(b.getvalue())
with sync_playwright() as pw:
 b=pw.chromium.launch(executable_path=__import__('shutil').which('chromium'),headless=True)
 for mode in ['changed','quota','cancel','duplicate','success']:
  ctx=b.new_context(offline=True)
  t=ctx.new_page()
  t.set_default_timeout(3500)
  calls=[]
  def route(r):
   url=r.request.url
   if url=='https://mock.invalid/':return r.fulfill(body=page,content_type='text/html;charset=utf-8')
   headers={'Access-Control-Allow-Origin':'*'}
   calls.append(url)
   if url.endswith('APIDOCS.md'):
    return r.fulfill(body=docs.replace('45 seconds','90 seconds') if mode=='changed' else docs,content_type='text/plain',headers=headers)
   assert url.startswith('https://image.pollinations.ai/prompt/A%20red%20sailboat') and url.endswith('&safe=true')
   if mode=='quota':return r.fulfill(status=402,headers=headers,body='blocked')
   return r.fulfill(body=images[0 if mode=='duplicate' else len(calls)//2-1],content_type='image/jpeg',headers=headers)
  errors=[]
  t.on('pageerror',lambda e:errors.append(e))
  t.route('**/*',route)
  t.goto('https://mock.invalid/')
  assert not calls and t.is_disabled('#run')
  t.check('input');t.click('#run')
  if mode in ['quota','changed']:
   t.wait_for_selector('#stop:disabled')
   assert len(calls)==(1 if mode=='changed' else 2)
   assert ('تغيّرت' if mode=='changed' else 'الحصة') in t.inner_text('output'), t.inner_text('output')
  else:
   t.wait_for_selector('article')
   assert len(calls)==2 and 'انتظار' in t.inner_text('output')
   if mode=='cancel':t.click('#stop')
   else:
    t.evaluate('Date.now=()=>performance.timeOrigin+60000')
    if mode=='success':
     t.wait_for_selector('article:nth-child(2)')
     t.evaluate('Date.now=()=>performance.timeOrigin+120000')
   t.wait_for_selector('#stop:disabled')
   assert t.locator('article').count()==(3 if mode=='success' else 1)
   if mode=='duplicate':assert 'مكررة' in t.inner_text('output')
   t.select_option('select',index=3)
   assert not t.is_disabled('input') and not t.is_checked('input') and not t.locator('article').count()
  assert not errors,errors
  print(mode,'PASS',len(calls))
  ctx.close()
