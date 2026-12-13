// Basic offline OOXML import. No macros, external relationships, remote images, or arbitrary HTML.
const WORD='http://schemas.openxmlformats.org/wordprocessingml/2006/main', REL='http://schemas.openxmlformats.org/officeDocument/2006/relationships';
const esc=s=>String(s??'').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
const children=(e,kind)=>Array.from(e?.children||[]).filter(x=>x.namespaceURI===WORD&&(!kind||x.localName===kind));
const child=(e,k)=>children(e,k)[0]; const w=(e,k='val')=>e?.getAttributeNS(WORD,k);
const enabled=(e,k)=>!!child(e,k)&&!['0','false','off'].includes(w(child(e,k)));
function safePath(n){return /^[a-zA-Z0-9_.\-/\[\] ]{1,200}$/.test(n)&&!n.split('/').includes('..')&&!n.startsWith('/');}
async function archive(file) {
    if(!/\.docx$/i.test(file.name)||file.size>8000000||file.size<22)throw Error('سند .docx تا ۸ مگابایت انتخاب کنید.');
    const bytes=new Uint8Array(await file.arrayBuffer()), v=new DataView(bytes.buffer), u=(o)=>v.getUint16(o,true), l=(o)=>v.getUint32(o,true);
    let end=bytes.length-22;
    for(;end>=Math.max(0,bytes.length-65557);end--)if(l(end)===0x06054b50&&end+22+u(end+20)===bytes.length)break;
    if(end<Math.max(0,bytes.length-65557)||u(end+4)||u(end+6)||u(end+8)!==u(end+10)||u(end+10)>400)throw Error('ساختار بستهٔ Word معتبر نیست.');
    const base=l(end+16), entries=new Map(), decoder=new TextDecoder('utf-8',{fatal:true});
    if(base+l(end+12)!==end)throw Error('ساختار بستهٔ Word معتبر نیست.');
    let offset=base, all=0;
    for(let j=0;j<u(end+10);j++){
        if(offset+46>end||l(offset)!==0x02014b50)throw Error('فهرست فایل‌های Word معتبر نیست.');
        const n=u(offset+28), next=offset+46+n+u(offset+30)+u(offset+32);
        if(next>end||u(offset+34))throw Error('ساختار بستهٔ Word معتبر نیست.');
        const name=decoder.decode(bytes.subarray(offset+46,offset+46+n)), size=l(offset+24), compressed=l(offset+20), method=u(offset+10), flags=u(offset+8), start=l(offset+42);
        if(entries.has(name)||(flags&1)||![0,8].includes(method)||size>8000000||(all+=size)>22000000)throw Error('فایل Word نامعتبر، رمزدار یا بیش از حد بزرگ است.');
        entries.set(name,{size,compressed,method,start});offset=next;
    }
    if(offset!==end||!entries.has('[Content_Types].xml')||[...entries.keys()].some(k=>/vbaProject/i.test(k)))throw Error('فقط سند Word بدون ماکرو پشتیبانی می‌شود.');
    return async function get(name,limit,required=true){
        const entry=entries.get(name);
        if(!entry){if(!required)return null;throw Error('بخش لازم در فایل Word موجود نیست.');}
        const {size,compressed,method,start}=entry;
        if(size>limit||start+30>base||l(start)!==0x04034b50||u(start+8)!==method)throw Error('بخش Word بزرگ یا نامعتبر است.');
        const from=start+30+u(start+26)+u(start+28);
        if(from+compressed>base||decoder.decode(bytes.subarray(start+30,start+30+u(start+26)))!==name)throw Error('بخش Word نامعتبر است.');
        const body=bytes.subarray(from,from+compressed);
        if(method===0) {if(body.length!==size)throw Error('اندازهٔ بخش Word معتبر نیست.');return body;}
        const stream=new Blob([body]).stream().pipeThrough(new DecompressionStream('deflate-raw')).getReader(), output=new Uint8Array(size);let pos=0;
        try {while(true){const {value,done}=await stream.read();if(done)break;if(pos+value.length>size)throw Error('بخش Word بیش از حد بزرگ است.');output.set(value,pos);pos+=value.length;}}
        finally {await stream.cancel().catch(()=>{});stream.releaseLock();}
        if(pos!==size)throw Error('اندازهٔ بخش Word معتبر نیست.');return output;
    };
}
function xml(bytes){
    if(!bytes)return null;
    const enc=bytes[0]===255&&bytes[1]===254?'utf-16le':bytes[0]===254&&bytes[1]===255?'utf-16be':'utf-8';
    const text=new TextDecoder(enc,{fatal:true}).decode(bytes);
    if(/<!DOCTYPE|<!ENTITY/i.test(text))throw Error('ساختار XML سند پشتیبانی نمی‌شود.');
    const doc=new DOMParser().parseFromString(text,'application/xml');
    if(doc.querySelector('parsererror'))throw Error('ساختار XML سند معتبر نیست.');return doc;
}
export async function readWord(file, image) {
    const get=await archive(file), doc=xml(await get('word/document.xml',2200000)), body=child(doc.documentElement,'body');
    if(!body||doc.documentElement.namespaceURI!==WORD)throw Error('متن سند پیدا نشد؛ فایل را با قالب استاندارد .docx ذخیره کنید.');
    if(doc.getElementsByTagName('*').length>13000)throw Error('سند Word بیش از حد پیچیده است.');
    const rels=xml(await get('word/_rels/document.xml.rels',220000,false)), relations=new Map();
    for(const r of Array.from(rels?.documentElement.children||[]))if(r.getAttribute('TargetMode')!=='External'&&r.getAttribute('Type')?.endsWith('/image')){
        const t=r.getAttribute('Target')||'', path=t.startsWith('/')?t.slice(1):`word/${t}`;
        if(safePath(path)&&path.startsWith('word/media/'))relations.set(r.getAttribute('Id'),path);
    }
    const nums=xml(await get('word/numbering.xml',220000,false)), abstract=new Map(), listMap=new Map();
    for(const a of children(nums?.documentElement,'abstractNum'))abstract.set(w(a,'abstractNumId'),new Map(children(a,'lvl').map(x=>[w(x,'ilvl'),w(child(x,'numFmt'))])));
    for(const n of children(nums?.documentElement,'num'))listMap.set(w(n,'numId'),abstract.get(w(child(n,'abstractNumId'))));
    let count=0, skipped=0;
    async function run(r) {
        const pr=child(r,'rPr'); let out='';
        for(const n of children(r)){
            if(n.localName==='t')out+=esc(n.textContent);else if(n.localName==='tab')out+='&nbsp;&nbsp;&nbsp;';else if(['br','cr'].includes(n.localName))out+='<br>';
            else if(n.localName==='drawing'||n.localName==='pict'){
                const b=Array.from(n.getElementsByTagName('*')).find(x=>x.localName==='blip'), path=relations.get(b?.getAttributeNS(REL,'embed'));
                const ext=path?.split('.').pop()?.toLowerCase(), mime={png:'image/png',jpg:'image/jpeg',jpeg:'image/jpeg',webp:'image/webp'}[ext];
                if(!image||!path||!mime||count>=3){skipped++;continue;}
                try{const src=await image(new Blob([await get(path,6000000)],{type:mime}));out+=`<img src="${src}" alt="تصویر سند Word">`;count++;}catch{skipped++;}
            }
        }
        for(const [key,tag] of [['b','strong'],['i','em'],['u','u'],['strike','s']])if(enabled(pr,key)&&w(child(pr,key))!=='none')out=`<${tag}>${out}</${tag}>`;
        const c=w(child(pr,'color')), sz=w(child(pr,'sz')), style=[];
        if(/^[0-9a-f]{6}$/i.test(c||''))style.push(`color:#${c}`);
        if(/^\d{1,3}$/.test(sz||'')){const px=Math.round(+sz*2/3);if(px>=8&&px<=64)style.push(`font-size:${px}px`);}
        if(style.length)out=`<span style="${style.join(';')}">${out}</span>`;
        return out;
    }
    async function render(block,depth=0) {
        if(depth>9)throw Error('جدول‌های تودرتوی Word بیش از حد پیچیده‌اند.');
        let out='', list='';
        const close=()=>{if(list){out+=`</${list}>`;list='';}};
        for(const e of children(block)){
            if(e.localName==='p'){
                const pr=child(e,'pPr'), num=child(pr,'numPr'), numId=w(child(num,'numId')), fmt=listMap.get(numId)?.get(w(child(num,'ilvl'))||'0');
                const mode=numId&&numId!=='0'?(fmt==='bullet'||!fmt?'ul':'ol'):'';
                if(mode!==list){close();if(mode){list=mode;out+=`<${list}>`;}}
                const heading=/^heading\s*([1-9])/i.exec(w(child(pr,'pStyle'))||'');
                const tag=mode?'li':heading?`h${Math.min(4,Number(heading[1])+1)}`:'p';
                const align={left:'left',right:'right',center:'center',both:'justify'}[w(child(pr,'jc'))], direction=child(pr,'bidi')&&!enabled(pr,'bidi')?'ltr':'rtl';
                let inner='';
                for(const r of children(e))if(r.localName==='r')inner+=await run(r);else if(['hyperlink','ins'].includes(r.localName))for(const t of children(r,'r'))inner+=await run(t);
                out+=`<${tag} dir="${direction}"${align?` style="text-align:${align}"`:''}>${inner||'<br>'}</${tag}>`;
            }else if(e.localName==='tbl'){
                close();out+='<figure class="table"><table><tbody>';
                for(const row of children(e,'tr')){out+='<tr>';for(const cell of children(row,'tc')){const raw=w(child(child(cell,'tcPr'),'gridSpan')), span=/^[1-9][0-9]?$/.test(raw||'')&&+raw<=40?raw:null;out+=`<td${span?` colspan="${span}"`:''}>${await render(cell,depth+1)}</td>`;}out+='</tr>';}
                out+='</tbody></table></figure>';
            }
            if(out.length>140000)throw Error('محتوای قابل‌ورود بیش از ظرفیت ویرایشگر است.');
        }
        close();return out;
    }
    return {html:await render(body),note:skipped?'متن درج شد؛ بعضی تصاویر به‌دلیل نوع، سقف یا مجوز وارد نشدند. قالب‌های پیچیده بازسازی نمی‌شوند.':'متن Word درج شد؛ لطفاً نتیجه را مرور و ذخیره کنید.'};
}
