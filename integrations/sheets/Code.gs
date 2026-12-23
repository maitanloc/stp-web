// Deploy privately with STP_SECRET and STP_TARGETS in Script Properties.
// Only approved D ranges. No insert, clear, formatting or formula changes.
function doPost(e) {
  const reply = obj => ContentService.createTextOutput(JSON.stringify(obj)).setMimeType(ContentService.MimeType.JSON)
  try {
    const {key,input} = JSON.parse(e.postData.contents)
    const settings = PropertiesService.getScriptProperties()
    if(typeof key!=='string'||key.length<32||key!==settings.getProperty('STP_SECRET')) throw Error()
    const target=JSON.parse(settings.getProperty('STP_TARGETS'))[input.year+'/'+input.gid]
    if(!target || !target.codes.includes(input.code)) throw Error()
    const lock=LockService.getScriptLock()
    lock.waitLock(10000)
    try {
      const book=SpreadsheetApp.openById(target.fileId)
      const sheet=book.getSheets().find(s=>String(s.getSheetId())===input.gid)
      if(!sheet||sheet.getName()!==target.name) throw Error()
      return reply({ok:true,lines:writeConfirmed(sheet,target,input)})
    } finally {lock.releaseLock()}
  } catch (_) {return reply({ok:false})}
}

function writeConfirmed(sheet,target,input) {
  const {start,lines}=input
  if(![start,target.first,target.last,target.headerRow].every(Number.isSafeInteger) ||
     !Array.isArray(lines)||!lines.length||lines.length>1000||start<target.first||
     start<=target.headerRow||start+lines.length-1>target.last||
     lines.some(x=>typeof x!=='string'||!x.trim()||/^\s*[=+\-@]|\{\{|\}\}/.test(x))) throw Error()
  const header=sheet.getRange(target.headerRow,4).getDisplayValue()
  if(header!==target.header||!/trích yếu/i.test(header))throw Error()
  const range=sheet.getRange(start,4,lines.length,1)
  if(range.isPartOfMerge()||!range.canEdit()||!range.isBlank()||
     range.getFormulas().some(r=>r[0])||range.getDataValidations().some(r=>r[0]))throw Error()
  range.setValues(lines.map(x=>[x]))
  SpreadsheetApp.flush()
  const actual=range.getDisplayValues().map(r=>r[0])
  if(actual.some((x,i)=>x!==lines[i]))throw Error()
  return actual
}
