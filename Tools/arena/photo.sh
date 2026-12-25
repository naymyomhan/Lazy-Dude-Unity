# Photos of the open scene in one picture: _Output/arena/views.png
cd "$(dirname "${BASH_SOURCE[0]}")/../.."; P="$(pwd -W)"; mkdir -p _Output/arena; bash Tools/arena/make.sh ArenaPhoto.Views; cd _Output/arena && python -c "
from PIL import Image
o=Image.new('RGB',(1920,1080))
for i in range(4): o.paste(Image.open(f'view{i+1}.png').resize((960,540)),(i%2*960,i//2*540))
o.save('views.png')"
