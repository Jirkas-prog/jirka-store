// Regenerate the desktop, Android and catalog icons from the approved Lagoon PNG using Node.js and sharp.
const fs=require('node:fs'),path=require('node:path'),sharp=require('sharp');
const root=path.join(__dirname,'..');
const save=(name,data)=>fs.writeFileSync(path.join(root,name),data);
async function build(){
 const master=fs.readFileSync(path.join(root,'assets/store-mark.png'));
 const sizes=[16,20,24,32,40,48,64,96,128,256];
 const all=await Promise.all(sizes.map(size=>sharp(master).resize(size,size).png().toBuffer()));
 const header=Buffer.alloc(6+sizes.length*16);
 header.writeUInt16LE(1,2);header.writeUInt16LE(sizes.length,4);
 let offset=header.length;
 all.forEach((data,i)=>{
   const at=6+i*16,size=sizes[i]%256;
   header[at]=header[at+1]=size;
   header.writeUInt16LE(1,at+4);header.writeUInt16LE(32,at+6);
   header.writeUInt32LE(data.length,at+8);header.writeUInt32LE(offset,at+12);
   offset+=data.length;
 });
 save('assets/store.ico',Buffer.concat([header,...all]));
 const android='src/Store.Android/Resources/drawable-nodpi';
 fs.mkdirSync(path.join(root,android),{recursive:true});
 save(android+'/hub_mark.png',await sharp(master).resize(512,512).png().toBuffer());
 save('assets/store.png',all[sizes.indexOf(64)]);
 for(const platform of ['windows','linux','macos','android']){
   save('src/Store.Windows/DockAssets/icons/jirka-store-'+platform+'.png',all.at(-1));
   save('store/jirka-store-'+platform+'/icon.png',all.at(-1));
 }
}
build().catch(err=>{console.error(err);process.exitCode=1});
