import { ClassicEditor, ButtonView, Plugin, Essentials, Paragraph, Heading, Bold, Italic, Underline, Strikethrough, Subscript, Superscript,
    Font, Alignment, List, Link, BlockQuote, Table, TableToolbar, ImageBlock, ImageInline, ImageCaption, ImageTextAlternative, ImageResizeEditing, ImageResizeHandles,
    GeneralHtmlSupport, HorizontalLine, TextPartLanguage } from '../vendor/ckeditor5-49.2.1/ckeditor5/ckeditor5.js';
import fa from '../vendor/ckeditor5-49.2.1/ckeditor5/translations/fa.js';
import { readWord } from './lms-word-import.js';

Object.assign(fa.fa.dictionary, {"Font Family":"قلم", Default:"پیش‌فرض",Language:"زبان بخش متن", "Choose language":"انتخاب زبان", "Remove language":"برداشتن زبان"});

const editors = new WeakMap(), jpeg = 'data:image/jpeg;base64,', imageTotal = 56000, imageSize = 32000;
const tags = new Set('p h2 h3 h4 strong em u s sub sup span a ul ol li blockquote br figure figcaption img table thead tbody tfoot tr th td hr'.split(' '));
const fonts = new Map([
    ['Vazirmatn', 'وزیرمتن'], ['Amiri', 'امیری'], ['Noto Naskh Arabic', 'نوتو نسخ'],
    ['Noto Sans Arabic', 'نوتو سنس'], ['Noto Kufi Arabic', 'نوتو کوفی']
]);
const styled = new Set('p h2 h3 h4 span li td th'.split(' '));
const discard = new Set(['script','style','object','embed','iframe','svg','math','video','audio','input','form','link','meta']);
function imageBytes(src) { const n=src.length-jpeg.length; return n/4*3-(src.endsWith('==')?2:src.endsWith('=')?1:0); }
function safeLink(v) { try { return v.length<=1000 && !/[\x00-\x1f\x7f]/.test(v) && ['https:','http:','mailto:'].includes(new URL(v).protocol); } catch { return false; } }
function styles(element) {
    const s=element.style, pairs=[];
    if (['right','left','center','justify'].includes(s.textAlign)) pairs.push(`text-align:${s.textAlign}`);
    if (/^(?:[89]|[1-5][0-9]|6[0-4])px$/.test(s.fontSize)) pairs.push(`font-size:${s.fontSize}`);
    for (const key of ['color','background-color']) {
        const v=s.getPropertyValue(key);
        if (/^(?:#[0-9a-f]{3}(?:[0-9a-f]{3})?|(?:rgb|hsl)\([0-9.,% ]{3,42}\))$/i.test(v)) pairs.push(`${key}:${v}`);
    }
    const family=s.fontFamily.trim().replace(/^["']|["']$/g, '');
    if (fonts.has(family)) pairs.push(`font-family:${family}`);
    return pairs.join(';');
}
// Keep only a bounded percentage; never persist arbitrary image CSS.
function imageWidth(node, out) {
    const value=node.style.width;
    if (!/^(?:(?:[1-9][0-9]?|0)(?:\.[0-9]+)?|100(?:\.0+)?)%$/.test(value)) return;
    const width=Math.min(100,Math.max(0.01,Number.parseFloat(value)));
    out.setAttribute('style',`width:${Number(width.toFixed(2))}%`);
}
function parse(html) { const t=document.createElement('template'); t.innerHTML=html; return t; }
function attrImage(src, legacy) { if (legacy && src===legacy) return 'ra-legacy-image'; if (src.startsWith(jpeg) && /^[A-Za-z0-9+/]+={0,2}$/.test(src.slice(jpeg.length))) return src; throw Error('تصویر باید با ابزار «درج تصویر» بارگذاری شود.'); }
export function encode(html,legacy) {
    const input=parse(html), xml=document.implementation.createDocument(null,'doc'), root=xml.documentElement;
    let count=0,total=0,legacyCount=0,hasContent=false,elements=0;
    function add(node,out,depth) {
        if (depth>26 || ++elements>7000) throw Error('ساختار سند بیش از حد پیچیده است.');
        if (node.nodeType===3) { hasContent ||= !!node.data.trim(); out.append(xml.createTextNode(node.data.replace(/[^\u0009\u000a\u000d\u0020-\uD7FF\uE000-\uFFFD\u{10000}-\u{10FFFF}]/gu,''))); return; }
        if (node.nodeType!==1 || discard.has(node.localName)) return;
        const k=node.localName;
        if (!tags.has(k)) { for (const n of node.childNodes) add(n,out,depth+1); return; }
        const e=xml.createElement(k); out.append(e);
        if (styled.has(k)) {
            if (['rtl','ltr'].includes(node.getAttribute('dir'))) e.setAttribute('dir',node.getAttribute('dir'));
            if (['fa','ar','en'].includes(node.getAttribute('lang'))) e.setAttribute('lang',node.getAttribute('lang'));
            const style=styles(node); if(style)e.setAttribute('style',style);
        }
        if (k==='a' && safeLink(node.getAttribute('href')||''))e.setAttribute('href',node.getAttribute('href'));
        if (k==='figure') { const cls=node.classList.contains('image')?'image':node.classList.contains('table')?'table':null; if(cls)e.setAttribute('class',cls); if(cls==='image')imageWidth(node,e); }
        if (k==='ol' && /^[1-9][0-9]{0,3}$/.test(node.getAttribute('start')||''))e.setAttribute('start',node.getAttribute('start'));
        if (k==='td'||k==='th') for(const a of ['colspan','rowspan']) { const v=node.getAttribute(a); if(/^[1-9][0-9]?$/.test(v||'')&&+v<=40)e.setAttribute(a,v); }
        if (k==='img') {
            const src=attrImage(node.getAttribute('src')||'',legacy); hasContent=true;
            if (src==='ra-legacy-image') { if(++legacyCount>1)throw Error('تصویر قدیمی را نمی‌توان چند بار درج کرد.'); }
            else { const bytes=imageBytes(src); total+=bytes; if(++count>3||bytes>imageSize||total>imageTotal)throw Error('حداکثر سه تصویر و مجموع ۵۶ کیلوبایت در متن مجاز است.'); }
            imageWidth(node,e); e.setAttribute('src',src); e.setAttribute('alt',(node.getAttribute('alt')||'').slice(0,250).replace(/[\x00-\x1f]/g,'')); return;
        }
        if(k==='hr'||k==='br') return;
        for (const child of node.childNodes) add(child,e,depth+1);
    }
    for (const node of input.content.childNodes) add(node,root,1);
    const result=hasContent?'RA-RICH-1\n'+new XMLSerializer().serializeToString(root):'';
    if(result.length>140000)throw Error('حجم متن یا تصویرها بیش از حد مجاز است.');
    return result;
}
export async function packImage(file) {
    if(file.size<=0||file.size>6000000||!/^image\/(jpeg|png|webp)$/.test(file.type))throw Error('تصویر PNG، JPEG یا WebP تا ۶ مگابایت انتخاب کنید.');
    const bitmap=await createImageBitmap(file);
    try {
        const c=document.createElement('canvas'), context=c.getContext('2d');
        for(const edge of [960,760,540,360,245,160]) {
            const scale=Math.min(1,edge/Math.max(bitmap.width,bitmap.height));
            c.width=Math.max(1,Math.round(bitmap.width*scale)); c.height=Math.max(1,Math.round(bitmap.height*scale));
            context.fillStyle='#fff'; context.fillRect(0,0,c.width,c.height);context.drawImage(bitmap,0,0,c.width,c.height);
            for(const q of [.83,.65,.47]) { const src=c.toDataURL('image/jpeg',q); if(imageBytes(src)<=imageSize)return src; }
        }
        throw Error('این تصویر برای درج در متن بیش از حد بزرگ است.');
    } finally { bitmap.close(); }
}
function appendWord(editor,html) {
    const fragment=editor.data.toModel(editor.data.processor.toView(html));
    editor.model.change(writer=>writer.insert(fragment,editor.model.document.getRoot(),'end'));
}
function escapeAttr(s) { return s.replaceAll('&','&amp;').replaceAll('"','&quot;').replaceAll('<','&lt;'); }
function insertPicture(editor, at, src, alt) {
    const model=editor.model;
    model.change(writer=>{
        const parent=at.parent;
        // At the end of a top-level paragraph, give the picture and its explanation their own lines.
        if (at.isAtEnd && parent.is('element','paragraph') && parent.parent===model.document.getRoot()) {
            const figure=writer.createElement('imageBlock',{src,alt});
            writer.insert(figure,parent,'after');
            const following=figure.nextSibling;
            if (following?.is('element','paragraph') && following.isEmpty) { writer.setSelection(following,0); return; }
            const explanation=writer.createElement('paragraph');
            writer.insert(explanation,figure,'after'); writer.setSelection(explanation,0);
            return;
        }
        const image=writer.createElement('imageInline',{src,alt});
        if (!model.schema.checkChild(at,'imageInline')) {
            if (parent===model.document.getRoot()) {
                const figure=writer.createElement('imageBlock',{src,alt});
                writer.insert(figure,at);
                const explanation=writer.createElement('paragraph'); writer.insert(explanation,figure,'after'); writer.setSelection(explanation,0);
                return;
            }
            throw Error('ابتدا نشانگر را در پاراگراف مورد نظر قرار دهید.');
        }
        writer.insert(image,at); writer.setSelection(image,'after');
    });
}
export async function mount(host, status, canImage, initial, legacy, dotnet, label, disabled) {
    const state={controller:new AbortController(), token:0, changed:false, locked:disabled, loading:false, initial, legacy,status, buttons:[]};
    const toolbarFiles = class extends Plugin {
        init() {
            const editor=this.editor;
            const register=(name,title,accept,asWord)=>editor.ui.componentFactory.add(name, locale=>{
                const button=new ButtonView(locale);
                button.set({label:title,tooltip:true,withText:true,isEnabled:!state.locked});
                state.buttons.push(button);
                const input=document.createElement('input');
                input.type='file';input.accept=accept;input.hidden=true;input.tabIndex=-1;
                host.parentElement.append(input);
                state.controller.signal.addEventListener('abort',()=>input.remove(),{once:true});
                let position;
                button.on('execute',()=>{
                    if(state.locked||state.loading||editor.isReadOnly)return;
                    position=editor.model.document.selection.getLastPosition();
                    input.value='';input.click();
                });
                input.addEventListener('change',()=>{
                    const file=input.files[0]; input.value='';
                    void apply(editor,file,asWord,position);
                },{signal:state.controller.signal});
                return button;
            });
            if(canImage) register('lmsPicture','درج تصویر','image/jpeg,image/png,image/webp',false);
            register('lmsWord','ورود Word (.docx)','.docx',true);
        }
    };
    async function apply(editor,file,asWord,position) {
        if(!file||state.loading||state.locked||state.controller.signal.aborted)return;
        state.loading=true; updateButtons(state); editor.enableReadOnlyMode('import');status.textContent='در حال پردازش در همین مرورگر…';
        try {
            if (!asWord && !position) throw Error('ابتدا نشانگر را در متن قرار دهید.');
            const src=asWord?null:await packImage(file);
            const alt=file.name.slice(0,200);
            const result=asWord?await readWord(file,canImage?packImage:null):{html:`<img src="${src}" alt="${escapeAttr(alt)}">`,note:''};
            if(state.controller.signal.aborted||state.locked)return;
            if(!encode(result.html,legacy))throw Error('محتوای قابل ویرایش در فایل پیدا نشد.');
            encode(editor.getData()+result.html,legacy);
            editor.disableReadOnlyMode('import');
            if(asWord)appendWord(editor,result.html); else insertPicture(editor,position,src,alt);
            editor.editing.view.focus();
            status.textContent=result.note||'تصویر در محل نشانگر درج شد.';
        } catch(e) { if(!state.controller.signal.aborted)status.textContent=e instanceof Error&&e.message?e.message:'فایل خوانده نشد.'; }
        finally {state.loading=false;if(!state.controller.signal.aborted){editor.disableReadOnlyMode('import');updateButtons(state);}}
    }
    editors.set(host,state);
    try {
        const editor=await ClassicEditor.create({attachTo:host,licenseKey:'GPL',translations:[fa],language:{ui:'fa',content:'fa',textPartLanguage:[{title:'فارسی',languageCode:'fa',textDirection:'rtl'},{title:'English',languageCode:'en',textDirection:'ltr'}]},
            root:{label,initialData:initial}, plugins:[Essentials,Paragraph,Heading,Bold,Italic,Underline,Strikethrough,Subscript,Superscript,Font,Alignment,List,Link,BlockQuote,Table,TableToolbar,ImageBlock,ImageInline,ImageCaption,ImageTextAlternative,ImageResizeEditing,ImageResizeHandles,GeneralHtmlSupport,HorizontalLine,TextPartLanguage,toolbarFiles],
            toolbar:{items:['undo','redo','|','heading','|','bold','italic','underline','strikethrough','subscript','superscript','|','fontFamily','fontSize','fontColor','fontBackgroundColor','|','alignment','bulletedList','numberedList','|','link','insertTable','blockQuote','horizontalLine','textPartLanguage','|',...(canImage?['lmsPicture']:[]),'lmsWord'],shouldNotGroupWhenFull:true},
            fontFamily:{options:['default',...[...fonts].map(([model,title])=>({title,model,view:{name:'span',styles:{'font-family':model}}}))]},
            fontSize:{options:[12,14,16,19,23,28,36],supportAllValues:true}, alignment:{options:['right','center','left','justify']},
            htmlSupport:{allow:[{name:/^(p|h[2-4]|li|span|td|th)$/,attributes:{dir:/^(rtl|ltr)$/,lang:/^(fa|en|ar)$/}}]},
            table:{contentToolbar:['tableColumn','tableRow','mergeTableCells']}, image:{resizeUnit:'%',toolbar:['imageTextAlternative','toggleImageCaption']}, link:{defaultProtocol:'https://'}
        });
        if (state.controller.signal.aborted) { await editor.destroy(); return; }
        state.editor=editor; state.baseline=editor.getData();
        if(disabled)editor.enableReadOnlyMode('lms');
        editor.model.document.on('change:data',()=>{state.changed=true;if(!state.notified){state.notified=true;dotnet.invokeMethodAsync('NotifyChanged').catch(()=>{});}});
        editor.editing.view.document.on('clipboardInput', (_evt,data)=>{
            let html=data.dataTransfer.getData('text/html');
            if (html) {
                // The template is inert, and the editor never receives external image URLs from the clipboard.
                const t=parse(html);t.content.querySelectorAll('img,svg,iframe,video,audio,object,embed,link,script').forEach(n=>n.remove());
                data.content=t.innerHTML;
            }
        },{priority:'high'});
    } catch(e) {state.controller.abort();editors.delete(host);throw e;}
}
function updateButtons(s) { for(const b of s.buttons)b.isEnabled=!s.locked&&!s.loading; }
export function setDisabled(host, lock) { const s=editors.get(host); if(!s?.editor||s.locked===lock)return;s.locked=lock;if(lock)s.editor.enableReadOnlyMode('lms');else s.editor.disableReadOnlyMode('lms'); updateButtons(s); }
export function capture(host) {
    const s=editors.get(host);if(!s?.editor)return {length:0,token:0,error:'ویرایشگر آماده نیست.'};
    if(s.loading)return {length:0,token:0,error:'صبر کنید تا پردازش فایل تمام شود.'};
    try {
        const html=s.editor.getData();
        if(!s.changed || html===s.baseline)return {length:-1,token:0,error:null};
        s.snapshot=encode(html,s.legacy);return {length:s.snapshot.length,token:++s.token,error:null};
    } catch(e) {return {length:0,token:0,error:e.message};}
}
export function readChunk(host,token,offset) { const s=editors.get(host);if(!s||s.token!==token)return '';let end=Math.min(offset+3000,s.snapshot.length);if(/[\uD800-\uDBFF]/.test(s.snapshot.charAt(end-1)))end--;return s.snapshot.slice(offset,end); }
export async function unmount(host) {const s=editors.get(host);if(!s)return;editors.delete(host);s.controller.abort();if(s.editor)await s.editor.destroy();}
