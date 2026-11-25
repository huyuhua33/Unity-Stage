import json
head=open('v3-head.html').read()
js=open('v3-script.js').read()
js=js.replace('/*ROOMS*/',open('rooms-v3.json').read().strip())
js=js.replace('/*SPRITES*/',open('sprites.json').read().strip())
js=js.replace('/*PLANS*/',open('plans-v3.json').read().strip())
open('check.js','w').write(js)
open('day4-throw.html','w').write(head+'<script>\n'+js+'\n</script>\n')
