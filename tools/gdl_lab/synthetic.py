"""Synthetic Home experiment only. No GDL input or GUI Designer libraries."""
import json
import sys
from pathlib import Path
from gdl import Node, Reader, encode, container, require


class Graph:
    def __init__(self):
        schema = json.loads(Path(__file__).with_name('types.json').read_text())
        self.types = schema['types']
        self.records = [Node(12,int(i),v) for i,v in schema['libraries'].items()]
        self.next_id = 5
        self.metadata = {}

    def alloc(self):
        self.next_id += 1
        return self.next_id

    def obj(self,key,values=None,inline=False,**kwargs):
        values = {**(values or {}), **kwargs}
        name,lib,fields = self.types[key]
        require(values.keys() <= fields.keys(), (key,values.keys()-fields.keys()))
        oid = 1 if key=='PBProject' else self.alloc()*(-1 if inline else 1)
        mid = self.metadata.setdefault(key,oid)
        r = Node(1 if mid!=oid else (5 if lib else 4),oid,{},(name,fields,lib,mid))
        if not inline:
            self.records.append(r)
        for field,(kind,info) in fields.items():
            value = values.get(field)
            if kind==0:
                value = 0 if value is None else value
            elif kind==4 and info[0].split('.')[-1].endswith(('Enum','SliderBitmap','CreateWidgetFlag')):
                value = self.obj(info[0].split('.')[-1],inline=True,value__=value or 0)
            elif value is None:
                value = Node(10,0)
            elif isinstance(value,str):
                value = Node(6,self.alloc(),value)
            require(kind==0 or isinstance(value,Node), field)
            r.value[field]=value
        return r if inline else Node(9,oid)

    def items(self,key,items=()):
        oid = self.alloc()
        arr = Node(7,oid,list(items),(len(items),(4,('Extron.GUICPro.'+key,2))))
        self.records.append(arr)
        return self.obj('List:'+key,_items=Node(9,oid),_size=len(items),_version=len(items))

    def color(self,hexcode=''):
        known = hexcode if isinstance(hexcode,int) else 0
        value = int('ff'+hexcode[1:],16) if hexcode and not known else 0
        return self.obj('PBColor',valueField=self.obj('Color',inline=True,value=value,knownColor=known,state=1 if known else 2),
                        paletteIndexField=-1,projectIDField='')

    def resource(self,key,name=''):
        return self.obj('PBResourceReference'+key,{
            'PBResourceReference+resourceTypeField':{'Font':7,'Border':6,'Image':2}[key],
            'PBResourceReference+resourceNameField':name,'PBObject+typeField':21})

    def font(self,size):
        return self.obj('PBFont',{'PBObject+typeField':22},nameField='Arial',pointSizeField=size,
                        styleField=self.obj('PBFontStyle'),
                        fontResourceReferenceField=self.resource('Font','Arial Regular Bold Italic'))  # E-011

    def style(self,text,fg,bg,size,alignment,border='',fill=''):
        return dict(textField=text,fontField=self.font(size),textAlignmentField=alignment,
                    textColorField=self.color(fg),backgroundFillColorField=self.color(bg),
                    borderField=self.resource('Border',border),borderColorField=self.color(),
                    borderFillColorField=self.color(fill),backgroundImageAlignmentField=3,
                    buttonImageAlignmentField=3,backgroundImageLayoutField=3,
                    backgroundImageKeyColorField=self.obj('PBKeyColor',colorField=self.color(27)),  # Transparent, E-011
                    buttonImageKeyColorField=self.obj('PBKeyColor',colorField=self.color(27)))

    def control(self,x,resources,children=None):
        kind = x['kind']
        native = x.get('native',{})
        k,typ,z = {'shape':('PBShape',13,0),'label':('PBLabel',11,8),
                   'button':('PBButton',7,10),'slider':('PBSlider',27,9),'page':('PBPage',4,-1)}[kind]
        v = {'PBObject+typeField':typ,'PBControlBase+nameField':x['name'],
             'PBControlBase+idField':x['objectId'],'PBControlBase+commentsField':'exui-key='+x['key'],
             'PBControlBase+mCreationFlags':2097154 if children else 2,
             'PBControl+<TLPImageID>k__BackingField':-1,'PBControl+dynamicTextField':True,
             'PBControl+zOrderField':x.get('z',z)}  # E-008: index in the page list, as GUI Designer writes
        for prefix in ('','PBControl+','PBControlBase+','PBDrawObject+'):
            for field,n in zip(('left','top','width','height'),x['rect'],strict=True):
                v[prefix+field+'Field']=n
            if prefix!='PBDrawObject+':
                v[prefix+'userIdField']=x['controlId'] or 0
        states = []
        size = x.get('font',{}).get('size',14.25)
        if kind=='button':
            for i,key in enumerate(('normal','feedback','pressed')):
                s=x['states'][key]
                states.append(self.obj('PBState',{'PBObject+typeField':19,
                    '<TLPImageID>k__BackingField':-1,'<TLPPressFeedbackStateID>k__BackingField':-1},
                    nameField=s['name'],idField=i,indexField=i,
                    **self.style(s['text'],s['textColor'],27,size,3,fill=s['fill'])))
            v['<TLPPressFeedbackStateID>k__BackingField']=2
        else:
            border=''
            if kind in ('shape','slider'):
                border='exui-border-'+x['key']
                data=self.obj('PBBorderInfo',typeField=1,cornerRadiusField=native['radius'],
                              lightAngleField=362,lightBrightnessField=1.75)
                resources.append(self.obj('PBBorderResource',{'PBResource+nameField':border,
                    'PBResource+languageField':'en-US','PBResource+dataField':data,
                    'PBResource+typeField':6,'PBResource+sizeField':474}))
            style=self.style(x.get('text',''),x.get('textColor',164 if kind=='slider' else 35),x.get('background',27 if kind=='label' else ''),
                             size,4 if kind=='label' else 3,border,
                             native.get('trackColor',x.get('fillColor',27)))
            if kind=='label':
                style['borderColorField']=self.color(27)
            if kind=='shape':
                v['PBControl+dynamicTextField']=False
            v.update({'PBControl+'+key:value for key,value in style.items()})
        if kind=='slider':
            v.update(minValueField=x['min'],maxValueField=x['max'],sliderTrackWidth=native['trackWidth'],
                     sliderFillColorField=self.color(x['fillColor']),sliderThumbWidth=native['thumbWidth'],
                     sliderThumbColorField=self.color(native['thumbColor']),sliderThumbHeight=native['thumbHeight'],
                     sliderThumbImageField=self.resource('Image','Slider Thumb'))  # 01-004 E-007
            v['<SliderThumbRectFactor>k__BackingField']=1.0
            for field in ('TLPMinValueImageID','TLPMaxValueImageID','SliderIndicatorImageID'):
                v['<'+field+'>k__BackingField']=-1
        if children:
            v['controlsField']=self.items('PBControl',children)
            v['PBControl+isSizeLockedField']=True
        v['PBControlBase+statesField']=self.obj('PBStates',mItems=self.items('PBState',states))
        return self.obj(k,v)

    def home(self,doc):
        require(doc['profile']=='tlp-pro-1025m' and [x['kind'] for x in doc['layers']]==
                ['shape','label','button','slider'],'only the Home fixture')
        resources=[]
        children=[self.control(dict(x,z=i),resources) for i,x in enumerate(doc['layers'])]
        pid=doc['page']['objectId']
        page=self.control(dict(doc['page'],kind='page',controlId=pid,rect=[0,0,1280,800]),resources,children)
        resolution=self.obj('Resolution',resolutionX=1280,resolutionY=800,dpi=149)
        platform=self.obj('PBTLP1025MPlatform',{
            'PBTouchPanelPlatformPro+supportedResolutions':self.items('Resolution',[resolution]),
            'PBPlatformPro+typeField':30,'PBPlatformPro+horizontalResolutionField':1280,
            'PBPlatformPro+verticalResolutionField':800,'PBPlatformPro+partNumberField':'60-1566-02'})
        empty=(1<<64)-1
        self.obj('PBProject',{'PBObject+typeField':26},nameField=doc['name'],versionInfoField='0.0.1',
            creationDateField=639014400000000000,revisionDateField=639014400000000000,
            applicationBuildVersionInfoField='1.28.0.7',languageField='en-US',defaultPageField=pid,
            idField='60d08119-984b-4bf7-b137-ef7b1497f261',isVersionFormattedField=True,
            applicationCategoryField='All-inclusive',buildStatusField=1,
            defaultLevelField=self.obj('PBObjectReference',projectIDField='',pageIDField=empty,
                                       objectIDField=empty,popupPageIDField=empty,objectTypeField=9),
            resourceSetField=self.obj('PBResourceSet',languageField='en-US',
                                       resourcesField=self.items('PBResource',resources)),
            paletteField=self.obj('PBPalette',itemsField=self.items('PBPaletteEntry'),versionField='0.0.0'),
            projectFont=self.font(12),contactsField=self.items('PBContact'),
            popupPageGroupsField=self.items('PBControlGroup'),platformField=platform,platformTypeField=30,
            screenSizeField=self.obj('Size',inline=True,width=1280,height=800),
            pagesField=self.items('PBPage',[page]),popupPagesField=self.items('PBPopupPage'))
        raw=encode(self.records)
        Reader(raw)
        return container(raw)


if __name__=='__main__':
    data=Graph().home(json.loads(Path(sys.argv[1]).read_text(encoding='utf8')))
    with Path(sys.argv[2]).open('xb') as f:
        f.write(data)

